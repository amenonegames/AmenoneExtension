using System;
using Identifier;
using LogicAbstract;
using MessagePipe;
using Root.Abstract;
using UnityEngine;
using Yarn;

namespace Logic
{
    public class DialogueHolder :
        IDialogueStartable , IDialogueOptionSelectedNotifier
        ,IDialogueContinuable, IDialogueNodeLookup
    {
        private const string DefaultStartNodeName = "START";

        private readonly Dialogue _dialogue;
        private readonly IAsyncPublisher<DialogueEventMessage> _eventPublisher;
        private readonly IAsyncPublisher<DialogueFailed> _failedPublisher;
        private readonly ITokenGettable _tokenGettable;
        private readonly IDialogueStateHolder _stateHolder;
        private int _yarnCallDepth;
        private string _reservedNodeName;
        private bool _isStartWaitingForContinue;

        public DialogueHolder(IDialogueFactory dialogueFactory,
            IAsyncPublisher<DialogueEventMessage> eventPublisher,
            IAsyncPublisher<DialogueFailed> failedPublisher,
            ITokenGettable TokenGettable,
            IDialogueStateHolder stateHolder)
        {
            _dialogue = dialogueFactory.Create();
            _eventPublisher = eventPublisher;
            _failedPublisher = failedPublisher;
            _tokenGettable = TokenGettable;
            _stateHolder = stateHolder;
        }

        public void Start() => Start(DefaultStartNodeName);

        public void Start(string nodeName)
        {
            if (_stateHolder.CurrentState != DialogueState.DialogueStop)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: a dialogue is running in state {_stateHolder.CurrentState}. Call Stop first.");
                return;
            }

            if (_isStartWaitingForContinue)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: a dialogue has just been started. Call Stop first.");
                return;
            }

            // Yarn の呼び出しの中（NodeEnd の購読など）で SetNode すると、次のノードの最初の行が飛ぶ。一番外側の呼び出しから戻ってから始める
            if (_yarnCallDepth > 0)
            {
                ReserveStartAfterYarnCall(nodeName);
                return;
            }

            StartNode(nodeName);
        }

        public void Stop()
        {
            _reservedNodeName = null;
            // Yarn の Stop は止まっている時も DialogueCompleteHandler を呼ぶので、止まっている時は NodeEnd を重ねて出さない
            if (IsStopped) return;

            _isStartWaitingForContinue = false;
            // Yarn の Stop から届く NodeEnd の購読の中で始めた次の会話を、後から止めてしまわないよう先に止める
            _eventPublisher.Publish(new DialogueEventMessage(DialogueEvent.StopDialogue), _tokenGettable.Get());
            CallYarn(_dialogue.Stop);
        }

        private bool IsStopped => _stateHolder.CurrentState == DialogueState.DialogueStop && !_isStartWaitingForContinue;

        public bool NodeExists(string nodeName) => _dialogue.NodeExists(nodeName);

        public void NotifyOptionSelected(int optionIndex) => _dialogue.SetSelectedOption(optionIndex);
        // 台本の誤り（<<jump>> 先の無いノードなど）で VM が投げると、NodeEnd は届かず対話が止まったままになる。
        // 例外をログに出し、止まった事を DialogueFailed で知らせる
        public void Continue()
        {
            _isStartWaitingForContinue = false;
            try
            {
                CallYarn(_dialogue.Continue);
            }
            catch (Exception exception)
            {
                ReportFailure(exception);
            }
        }

        private void ReserveStartAfterYarnCall(string nodeName)
        {
            if (_reservedNodeName != null)
            {
                Debug.LogWarning($"Start('{nodeName}') ignored: Start('{_reservedNodeName}') is already waiting for the Yarn call to return.");
                return;
            }

            _reservedNodeName = nodeName;
        }

        private void StartNode(string nodeName)
        {
            _dialogue.SetNode(nodeName);
            _isStartWaitingForContinue = true;
            // 最初の Continue は、StartDialogue を受けて VMRunning に入った状態機械が呼ぶ
            _eventPublisher.Publish(new DialogueEventMessage(DialogueEvent.StartDialogue),_tokenGettable.Get());
        }

        private void CallYarn(Action yarnCall)
        {
            _yarnCallDepth++;
            try
            {
                yarnCall();
            }
            catch
            {
                _reservedNodeName = null;
                throw;
            }
            finally
            {
                _yarnCallDepth--;
            }

            if (_yarnCallDepth == 0) StartReservedNode();
        }

        private void StartReservedNode()
        {
            if (_reservedNodeName == null) return;
            var nodeName = _reservedNodeName;
            _reservedNodeName = null;
            try
            {
                StartNode(nodeName);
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