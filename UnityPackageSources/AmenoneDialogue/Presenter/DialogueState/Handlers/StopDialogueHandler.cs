using System.Threading;
using Cysharp.Threading.Tasks;
using Identifier;
using LogicAbstract;
using MessagePipe;
using Presenter.DialogueState.Base;
using ViewAbstract;

namespace Presenter.DialogueState.Handlers
{
    public class StopDialogueHandler : DialogueStateHandlerBase
    {
        private const int NoSelectedOptionIndex = -1;

        public override Identifier.DialogueState State => Identifier.DialogueState.DialogueStop;
        private readonly IAsyncPublisher<InputStateMessage> _inputStatePublisher;
        private readonly IOptionDistributable _optionDistributable;

        public StopDialogueHandler(IDialogueStateHolder stateHolder, DialogueStateQueue queue,
            IAsyncPublisher<InputStateMessage> inputStatePublisher, IOptionDistributable optionDistributable)
            : base(stateHolder, queue)
        {
            _inputStatePublisher = inputStatePublisher;
            _optionDistributable = optionDistributable;
        }

        // キューの順番を待つと、止めた直後に呼ばれた Start が止める前の状態で弾かれるので、キューを通さずに移る
        public override async UniTask HandleAsync(CancellationToken token)
        {
            StateHolder.Transition(State);
            try
            {
                Queue.CancelEnqueuedActions();
            }
            finally
            {
                await ClearDialogueViewAsync(token);
            }
        }

        private async UniTask ClearDialogueViewAsync(CancellationToken token)
        {
            await _inputStatePublisher.PublishAsync(new InputStateMessage(InputState.NoAction), token);
            await _optionDistributable.ClearOptionsAsync(NoSelectedOptionIndex, token);
        }
    }
}
