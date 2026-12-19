using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Identifier;
using LogicAbstract;
using MessagePipe;
using Root.Abstract;
using UnityEngine;
using Yarn;

namespace Logic
{
    // Yarn 3.3 の VM は、渡した ValueTask が終わると自分で次へ進む。台詞・選択肢・命令ごとに待ちを返し、Advance で 1 手ずつ進める
    public sealed class YarnDialogueStepper : IDialogueResponder, IDisposable
    {
        private enum Phase
        {
            Idle,
            WaitingForFirstAdvance,
            Running,
            Ending,
            Faulted,
        }

        private readonly Dialogue _dialogue;
        private readonly DialogueFunctionLibrary _functions;
        private readonly IAsyncPublisher<DialogueLineEventMessage> _linePublisher;
        private readonly IAsyncPublisher<DialogueOptionEventMessage> _optionPublisher;
        private readonly IAsyncPublisher<DialogueCommandEventMessage> _commandPublisher;
        private readonly IAsyncPublisher<NodeStart> _nodeStartPublisher;
        private readonly IAsyncPublisher<NodeEnd> _nodeEndPublisher;
        private readonly IAsyncPublisher<DialogueEventMessage> _eventPublisher;
        private readonly CancellationTokenSource _lifetime;
        private readonly CancellationToken _lifetimeToken;
        private Phase _phase = Phase.Idle;
        private TaskCompletionSource<int> _pendingStep;
        private int[] _offeredOptionIds;
        private int _selectedOptionIndex = Dialogue.NoOptionSelected;
        private bool _isDisposed;

        public YarnDialogueStepper(
            IDialogueFactory dialogueFactory,
            DialogueFunctionLibrary functions,
            IAsyncPublisher<DialogueLineEventMessage> linePublisher,
            IAsyncPublisher<DialogueOptionEventMessage> optionPublisher,
            IAsyncPublisher<DialogueCommandEventMessage> commandPublisher,
            IAsyncPublisher<NodeStart> nodeStartPublisher,
            IAsyncPublisher<NodeEnd> nodeEndPublisher,
            IAsyncPublisher<DialogueEventMessage> eventPublisher,
            ITokenGettable tokenGettable)
        {
            _dialogue = dialogueFactory.Create();
            _dialogue.Responder = this;
            _functions = functions;
            _linePublisher = linePublisher;
            _optionPublisher = optionPublisher;
            _commandPublisher = commandPublisher;
            _nodeStartPublisher = nodeStartPublisher;
            _nodeEndPublisher = nodeEndPublisher;
            _eventPublisher = eventPublisher;
            _lifetime = CancellationTokenSource.CreateLinkedTokenSource(tokenGettable.Get());
            _lifetimeToken = _lifetime.Token;
            RegisterCloseWithoutExecutionContext();
        }

        public bool IsClosed => _lifetimeToken.IsCancellationRequested;
        public bool IsWaitingForFirstAdvance => _phase == Phase.WaitingForFirstAdvance;
        public bool IsRunning => _phase == Phase.Running;
        public bool IsEnding => _phase == Phase.Ending;
        public bool HasOpenDialogue => _phase is Phase.WaitingForFirstAdvance or Phase.Running or Phase.Faulted;

        public bool NodeExists(string nodeName) => _dialogue.NodeExists(nodeName);

        private bool IsWaitingForOptions => _offeredOptionIds != null;

        public void Prepare(string nodeName)
        {
            // HandleNodeStart と PrepareForLines はすぐに終わるので、SetNode は同期で終わる。無いノードの例外もここで投げる
            _dialogue.SetNode(nodeName).GetAwaiter().GetResult();
            _phase = Phase.WaitingForFirstAdvance;
        }

        public async ValueTask RunAsync()
        {
            _phase = Phase.Running;
            try
            {
                await _dialogue.Start(_lifetimeToken);
            }
            catch
            {
                // VM は例外で抜けると走っている印を残すので、止めて次の Start を受けられるようにする
                StopVirtualMachine();
                // ハンドラーの発行の途中で投げると、待ちが残る。次の会話の前の Continue が古い待ちを完了させないよう片付ける
                CompletePendingStep(Dialogue.NoOptionSelected);
                _phase = Phase.Faulted;
                throw;
            }
            _phase = Phase.Idle;
        }

        public void Advance()
        {
            if (IsClosed) return;
            if (_pendingStep == null)
            {
                Debug.LogWarning("Continue ignored: the dialogue is not waiting for a line, options or a command.");
                return;
            }

            if (IsWaitingForOptions && _selectedOptionIndex == Dialogue.NoOptionSelected)
            {
                Debug.LogWarning("Continue ignored: no option has been selected.");
                return;
            }

            CompletePendingStep(_selectedOptionIndex);
        }

        public void SelectOption(int optionIndex)
        {
            if (IsClosed) return;
            if (!IsWaitingForOptions)
            {
                Debug.LogWarning($"NotifyOptionSelected({optionIndex}) ignored: the dialogue is not waiting for an option.");
                return;
            }

            if (Array.IndexOf(_offeredOptionIds, optionIndex) < 0)
            {
                Debug.LogWarning($"NotifyOptionSelected({optionIndex}) ignored: the offered option IDs are {string.Join(", ", _offeredOptionIds)}.");
                return;
            }

            _selectedOptionIndex = optionIndex;
        }

        public void Stop()
        {
            switch (_phase)
            {
                case Phase.WaitingForFirstAdvance:
                case Phase.Faulted:
                    StopVirtualMachine();
                    CompletePendingStep(Dialogue.NoOptionSelected);
                    _phase = Phase.Idle;
                    PublishDialogueCompleted();
                    break;
                case Phase.Running:
                    _phase = Phase.Ending;
                    StopVirtualMachine();
                    // 待ちを例外で終えると、VM は HandleDialogueComplete を呼ばずに抜ける。止めた時も通常の完了で返す
                    CompletePendingStep(Dialogue.NoOptionSelected);
                    break;
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        public ValueTask HandleLine(Line line, CancellationToken token)
        {
            var step = BeginStep(null);
            _linePublisher.Publish(new DialogueLineEventMessage(
                DialogueEvent.LineVisualizeRequested,
                new DialogueLineContext(ToLogicLineData(line))));
            return new ValueTask(step);
        }

        public ValueTask<int> HandleOptions(OptionSet options, CancellationToken token)
        {
            var step = BeginStep(OptionIdsOf(options));
            _optionPublisher.Publish(new DialogueOptionEventMessage(
                DialogueEvent.OptionsVisualizeRequested,
                new DialogueOptionContext(ToLogicOptionData(options))));
            return new ValueTask<int>(step);
        }

        public ValueTask HandleCommand(Command command, CancellationToken token)
        {
            var step = BeginStep(null);
            _commandPublisher.Publish(new DialogueCommandEventMessage(
                DialogueEvent.CommandRunRequested,
                new DialogueCommandContext(command.Text)));
            return new ValueTask(step);
        }

        public ValueTask HandleNodeStart(string node, CancellationToken token)
        {
            _nodeStartPublisher.Publish(new NodeStart(new NodeStartContext(node)));
            return default;
        }

        public ValueTask HandleNodeComplete(string node, CancellationToken token) => default;

        public ValueTask HandleDialogueComplete()
        {
            _phase = Phase.Ending;
            if (!IsClosed) PublishDialogueCompleted();
            return default;
        }

        public ValueTask PrepareForLines(List<string> lineIDs, CancellationToken token) => default;

        public bool CanCallFunction(string functionName) =>
            IsVisitTrackingFunction(functionName) || _functions.Contains(functionName);

        public ValueTask<IConvertible> InvokeFunction(string functionName, IConvertible[] parameters, CancellationToken token) =>
            new(CallFunction(functionName, parameters));

        // visited と visited_count は、Yarn の標準の関数でなく、対話を動かす側が答える決まり
        private IConvertible CallFunction(string functionName, IConvertible[] parameters) => functionName switch
        {
            StandardLibrary.EngineProvidedFunctionNames.Visited => _dialogue.GetNodeVisitCount(NodeNameOf(parameters)) > 0,
            StandardLibrary.EngineProvidedFunctionNames.VisitedCount => (int)_dialogue.GetNodeVisitCount(NodeNameOf(parameters)),
            _ => _functions.Invoke(functionName, parameters),
        };

        private static bool IsVisitTrackingFunction(string functionName) =>
            functionName is StandardLibrary.EngineProvidedFunctionNames.Visited or StandardLibrary.EngineProvidedFunctionNames.VisitedCount;

        private static string NodeNameOf(IConvertible[] parameters) => parameters[0].ToString(CultureInfo.InvariantCulture);

        // 購読の中から Advance や Stop が呼ばれても届くよう、発行より先に待ちを置く
        private Task<int> BeginStep(int[] offeredOptionIds)
        {
            _pendingStep = new TaskCompletionSource<int>();
            _offeredOptionIds = offeredOptionIds;
            _selectedOptionIndex = Dialogue.NoOptionSelected;
            return _pendingStep.Task;
        }

        // 同じスレッドで完了させると、VM の await の続きはこの呼び出しの中で走り、次の待ちまで進んでから戻る
        private void CompletePendingStep(int selectedOptionIndex)
        {
            var step = _pendingStep;
            _pendingStep = null;
            _offeredOptionIds = null;
            _selectedOptionIndex = Dialogue.NoOptionSelected;
            step?.TrySetResult(selectedOptionIndex);
        }

        // ExecutionContext を流して登録すると、コールバックの中の SynchronizationContext が複製に替わり、
        // 待ちを完了させても VM の await の続きが次のフレームへ回る。流さずに登録し、Close の中で VM を終わりまで進める
        private void RegisterCloseWithoutExecutionContext()
        {
            if (ExecutionContext.IsFlowSuppressed())
            {
                _lifetimeToken.Register(Close);
                return;
            }

            using (ExecutionContext.SuppressFlow()) _lifetimeToken.Register(Close);
        }

        private void StopVirtualMachine() => _dialogue.Stop().GetAwaiter().GetResult();

        private void Close()
        {
            if (_phase is Phase.WaitingForFirstAdvance or Phase.Faulted)
            {
                StopVirtualMachine();
                _phase = Phase.Idle;
            }
            CompletePendingStep(Dialogue.NoOptionSelected);
        }

        // NodeEnd を受けた側がすぐ次の Start を呼べるよう、NodeEnd より先に状態を DialogueStop へ戻す
        private void PublishDialogueCompleted()
        {
            _eventPublisher.Publish(new DialogueEventMessage(DialogueEvent.StopDialogue));
            _nodeEndPublisher.Publish(new NodeEnd());
        }

        private static LogicLineData ToLogicLineData(Line line) => new(line.ID, line.Substitutions);

        private static int[] OptionIdsOf(OptionSet options)
        {
            var ids = new int[options.Options.Length];
            for (var i = 0; i < options.Options.Length; i++) ids[i] = options.Options[i].ID;
            return ids;
        }

        private static LogicOptionData[] ToLogicOptionData(OptionSet options)
        {
            var logicOptions = new LogicOptionData[options.Options.Length];
            for (var i = 0; i < options.Options.Length; i++)
            {
                var option = options.Options[i];
                logicOptions[i] = new LogicOptionData(option.ID, ToLogicLineData(option.Line), option.IsAvailable);
            }
            return logicOptions;
        }
    }
}
