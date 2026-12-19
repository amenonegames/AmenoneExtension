using System;
using Cysharp.Threading.Tasks;
using Identifier;
using LogicAbstract;
using MessagePipe;
using Root.Abstract;
using UnityEngine;

namespace Logic
{
    public class DialogueHolder :
        IDialogueStartable , IDialogueOptionSelectedNotifier
        ,IDialogueContinuable, IDialogueNodeLookup
    {
        private const string DefaultStartNodeName = "START";

        private readonly YarnDialogueStepper _stepper;
        private readonly IAsyncPublisher<DialogueEventMessage> _eventPublisher;
        private readonly IAsyncPublisher<DialogueFailed> _failedPublisher;
        private readonly ITokenGettable _tokenGettable;
        private readonly IDialogueStateHolder _stateHolder;
        private string _reservedNodeName;

        public DialogueHolder(YarnDialogueStepper stepper,
            IAsyncPublisher<DialogueEventMessage> eventPublisher,
            IAsyncPublisher<DialogueFailed> failedPublisher,
            ITokenGettable TokenGettable,
            IDialogueStateHolder stateHolder)
        {
            _stepper = stepper;
            _eventPublisher = eventPublisher;
            _failedPublisher = failedPublisher;
            _tokenGettable = TokenGettable;
            _stateHolder = stateHolder;
        }

        public void Start() => Start(DefaultStartNodeName);

        public void Start(string nodeName)
        {
            if (_stepper.IsClosed) return;

            if (_stateHolder.CurrentState != DialogueState.DialogueStop)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: a dialogue is running in state {_stateHolder.CurrentState}. Call Stop first.");
                return;
            }

            if (_stepper.IsRunning)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: the running dialogue is waiting for a line, options or a command. Call Stop first.");
                return;
            }

            if (_stepper.IsWaitingForFirstAdvance)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: a dialogue has just been started. Call Stop first.");
                return;
            }

            // 終わりかけの会話（NodeEnd の購読の中など）で始めると、その会話のタスクの残りが次の会話の状態を上書きする。会話のタスクが終わってから始める
            if (_stepper.IsEnding)
            {
                ReserveStartAfterDialogueEnds(nodeName);
                return;
            }

            StartNode(nodeName);
        }

        public void Stop()
        {
            _reservedNodeName = null;
            if (IsStopped) return;

            // 止めた会話の NodeEnd の購読の中で始めた次の会話を、後から止めてしまわないよう先に止める
            _eventPublisher.Publish(new DialogueEventMessage(DialogueEvent.StopDialogue), _tokenGettable.Get());
            _stepper.Stop();
        }

        private bool IsStopped =>
            _stepper.IsClosed || (_stateHolder.CurrentState == DialogueState.DialogueStop && !_stepper.HasOpenDialogue);

        public bool NodeExists(string nodeName) => _stepper.NodeExists(nodeName);

        public void NotifyOptionSelected(int optionIndex) => _stepper.SelectOption(optionIndex);

        public void Continue()
        {
            if (_stepper.IsWaitingForFirstAdvance)
            {
                RunDialogueAsync().Forget();
                return;
            }

            _stepper.Advance();
        }

        // 台本の誤り（<<jump>> 先の無いノードなど）で VM が投げると、NodeEnd は届かず対話が止まったままになる。
        // 例外をログに出し、止まった事を DialogueFailed で知らせる
        private async UniTaskVoid RunDialogueAsync()
        {
            try
            {
                await _stepper.RunAsync();
            }
            catch (Exception exception)
            {
                _reservedNodeName = null;
                ReportFailure(exception);
            }

            StartReservedNode();
        }

        private void ReserveStartAfterDialogueEnds(string nodeName)
        {
            if (_reservedNodeName != null)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: Start('{_reservedNodeName}') is already waiting for the dialogue to end.");
                return;
            }

            _reservedNodeName = nodeName;
        }

        private void StartNode(string nodeName)
        {
            _stepper.Prepare(nodeName);
            // 最初の Continue は、StartDialogue を受けて VMRunning に入った状態機械が呼ぶ
            _eventPublisher.Publish(new DialogueEventMessage(DialogueEvent.StartDialogue),_tokenGettable.Get());
        }

        private void StartReservedNode()
        {
            if (_reservedNodeName == null) return;
            var nodeName = _reservedNodeName;
            _reservedNodeName = null;
            try
            {
                Start(nodeName);
            }
            catch (Exception exception)
            {
                ReportFailure(exception);
            }
        }

        private void ReportFailure(Exception exception)
        {
            Debug.LogException(exception);
            _failedPublisher.Publish(new DialogueFailed(exception), _tokenGettable.Get());
        }
    }
}
