using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Identifier;
using LogicAbstract;
using MessagePipe;
using NUnit.Framework;
using Presenter.DialogueState;
using Presenter.DialogueState.Base;
using Presenter.DialogueState.Handlers;
using Presenter.InputSwitch;
using RootContainer;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using ViewAbstract;

namespace Messaging.Tests
{
    public sealed class StopAndRestartIntegrationTest
    {
        private const int WaitLimitMilliseconds = 5000;

        private IObjectResolver _root;
        private IScopedObjectResolver _presenterScope;
        private TransitionTableStateHolder _stateHolder;
        private ButtonRecorder _fastForwardButton;
        private ButtonRecorder _textFeedButton;

        [SetUp]
        public void SetUp()
        {
            _stateHolder = new TransitionTableStateHolder();
            _fastForwardButton = new ButtonRecorder();
            _textFeedButton = new ButtonRecorder();
            var rootBuilder = new ContainerBuilder();
            rootBuilder.RegisterDialogueMessaging();
            rootBuilder.Register<CancellationTokenHolder>(Lifetime.Singleton).AsImplementedInterfaces();
            _root = rootBuilder.Build();

            _presenterScope = _root.CreateScope(builder =>
            {
                builder.Register<DialogueStateQueue>(Lifetime.Singleton);
                builder.RegisterInstance(_stateHolder).As<IDialogueStateHolder>();
                builder.Register<LineRequestingDialogue>(Lifetime.Singleton).As<IDialogueContinuable>();
                builder.RegisterInstance(new IdleOptionDistributable()).As<IOptionDistributable>();
                builder.RegisterInstance(new IdleLineDistributable()).As<ILineDistributable>();
                builder.Register<ITextFeedButtonActivatable>(_ => _textFeedButton, Lifetime.Singleton);
                builder.Register<ITextFastForwardButtonActivatable>(_ => _fastForwardButton, Lifetime.Singleton);
                builder.Register<VMRunningHandler>(Lifetime.Singleton);
                builder.Register<ControllableLineHandler>(Lifetime.Singleton);
                builder.Register<WaitingForTextFeedHandler>(Lifetime.Singleton);
                builder.Register<StopDialogueHandler>(Lifetime.Singleton);
                builder.Register(resolver =>
                {
                    var registry = new DialogueEventHandlerRegistry(resolver.Resolve<IDialogueStateHolder>());
                    registry.Register(resolver.Resolve<VMRunningHandler>());
                    registry.Register(resolver.Resolve<ControllableLineHandler>());
                    registry.Register(resolver.Resolve<WaitingForTextFeedHandler>());
                    registry.Register(resolver.Resolve<StopDialogueHandler>());
                    return registry;
                }, Lifetime.Singleton);
                builder.RegisterEntryPoint<DialogueEventPresenter>();
                builder.RegisterEntryPoint<InputSwitchPresenter>();
            });
        }

        [TearDown]
        public void TearDown()
        {
            _presenterScope?.Dispose();
            _root?.Dispose();
        }

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator LineVisualizeFinish_StaleTokenAfterRestartedDialogueEnteredVisualizingLine_ShouldNotChangeTheState() => UniTask.ToCoroutine(async () =>
        {
            Publish(DialogueEvent.StartDialogue);
            await WaitUntilLineEnteredCount(1);
            var staleToken = LineHandler().EnteredTokens[0];

            Publish(DialogueEvent.StopDialogue);
            LineHandler().KeepsShowingUntilCanceled = false;
            Publish(DialogueEvent.StartDialogue);
            await WaitUntilLineEnteredCount(2);
            await UniTask.Yield();
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(Identifier.DialogueState.VisualizingLine));

            EventPublisher().Publish(new DialogueEventMessage(DialogueEvent.LineVisualizeFinish), staleToken);
            await UniTask.Yield();
            Assert.That(staleToken.IsCancellationRequested, Is.True);
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(Identifier.DialogueState.VisualizingLine));

            EventPublisher().Publish(new DialogueEventMessage(DialogueEvent.LineVisualizeFinish), CancellationToken.None);
            await UniTask.WaitUntil(() => _stateHolder.CurrentState == Identifier.DialogueState.WaitingForTextFeed);
            LogAssert.NoUnexpectedReceived();
        });

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator InputStateMessage_StaleTokenAfterStop_ShouldNotReactivateTheButtons() => UniTask.ToCoroutine(async () =>
        {
            Publish(DialogueEvent.StartDialogue);
            await WaitUntilLineEnteredCount(1);
            var staleToken = LineHandler().EnteredTokens[0];
            Assert.That(_fastForwardButton.IsActive, Is.True);

            Publish(DialogueEvent.StopDialogue);
            await UniTask.Yield();
            Assert.That(_fastForwardButton.IsActive, Is.False);
            InputStatePublisher().Publish(new InputStateMessage(InputState.OnlyFastForward), staleToken);
            InputStatePublisher().Publish(new InputStateMessage(InputState.WaitTextFeed), staleToken);

            Assert.That(staleToken.IsCancellationRequested, Is.True);
            Assert.That(_fastForwardButton.IsActive, Is.False);
            Assert.That(_textFeedButton.IsActive, Is.False);
            LogAssert.NoUnexpectedReceived();
        });

        private void Publish(DialogueEvent dialogueEvent) =>
            EventPublisher().Publish(new DialogueEventMessage(dialogueEvent), CancellationToken.None);

        private IAsyncPublisher<DialogueEventMessage> EventPublisher() => _root.Resolve<IAsyncPublisher<DialogueEventMessage>>();

        private IAsyncPublisher<InputStateMessage> InputStatePublisher() => _root.Resolve<IAsyncPublisher<InputStateMessage>>();

        private ControllableLineHandler LineHandler() => _presenterScope.Resolve<ControllableLineHandler>();

        private UniTask WaitUntilLineEnteredCount(int count) => UniTask.WaitUntil(() => LineHandler().EnteredTokens.Count >= count);

        // 実物の VisualizingLineHandler は、通知のテストのアセンブリが参照しない amenone.dialogue.adapter.abstract の型を受けるので、同じ順で入力を通知する代わりの物を使う
        private sealed class ControllableLineHandler : DialogueStateHandlerBase<DialogueLineContext>
        {
            private readonly IAsyncPublisher<InputStateMessage> _inputStatePublisher;

            public ControllableLineHandler(IDialogueStateHolder stateHolder, DialogueStateQueue queue, IAsyncPublisher<InputStateMessage> inputStatePublisher)
                : base(stateHolder, queue) => _inputStatePublisher = inputStatePublisher;

            public override Identifier.DialogueState State => Identifier.DialogueState.VisualizingLine;

            public List<CancellationToken> EnteredTokens { get; } = new();

            public bool KeepsShowingUntilCanceled { get; set; } = true;

            protected override async UniTask OnEnterState(DialogueLineContext context, CancellationToken token)
            {
                EnteredTokens.Add(token);
                await _inputStatePublisher.PublishAsync(new InputStateMessage(InputState.OnlyFastForward), token);
                if (KeepsShowingUntilCanceled) await UniTask.Never(token);
            }
        }

        private sealed class LineRequestingDialogue : IDialogueContinuable
        {
            private readonly IAsyncPublisher<DialogueLineEventMessage> _linePublisher;

            public LineRequestingDialogue(IAsyncPublisher<DialogueLineEventMessage> linePublisher) => _linePublisher = linePublisher;

            public void Continue() => _linePublisher.Publish(new DialogueLineEventMessage(
                DialogueEvent.LineVisualizeRequested,
                new DialogueLineContext(new LogicLineData("line", Array.Empty<string>()))));
        }

        // 実物の DialogueStateHolder は、通知のテストのアセンブリが参照しない amenone.dialogue.logic にあるので、このテストで通る遷移だけを同じ表で持つ
        private sealed class TransitionTableStateHolder : IDialogueStateHolder
        {
            public Identifier.DialogueState CurrentState { get; private set; } = Identifier.DialogueState.DialogueStop;

            public bool CanTransition(DialogueEvent trigger, out Identifier.DialogueState nextState)
            {
                Identifier.DialogueState? transitionTarget = (CurrentState, trigger) switch
                {
                    (Identifier.DialogueState.DialogueStop, DialogueEvent.StartDialogue) => Identifier.DialogueState.VMRunning,
                    (Identifier.DialogueState.VMRunning, DialogueEvent.LineVisualizeRequested) => Identifier.DialogueState.VisualizingLine,
                    (Identifier.DialogueState.VisualizingLine, DialogueEvent.LineVisualizeFinish) => Identifier.DialogueState.WaitingForTextFeed,
                    (_, DialogueEvent.StopDialogue) => Identifier.DialogueState.DialogueStop,
                    _ => null
                };
                nextState = transitionTarget ?? CurrentState;
                return transitionTarget.HasValue;
            }

            public bool CanHandleInterrupt(DialogueInterruptEvent interruptEvent) => false;

            public void Transition(Identifier.DialogueState state) => CurrentState = state;
        }

        private sealed class ButtonRecorder : ITextFeedButtonActivatable, ITextFastForwardButtonActivatable
        {
            public bool IsActive { get; private set; }

            public void Activate() => IsActive = true;

            public void Deactivate() => IsActive = false;
        }

        private sealed class IdleOptionDistributable : IOptionDistributable
        {
            public UniTask DistributeOptionAsync(OptionViewContext context, CancellationToken cancellationToken) => UniTask.CompletedTask;

            public UniTask ClearOptionsAsync(int selectedIndex, CancellationToken cancellationToken) => UniTask.CompletedTask;
        }

        private sealed class IdleLineDistributable : ILineDistributable
        {
            public UniTask PreparedLineAsync(LineViewContext context, CancellationToken token) => UniTask.CompletedTask;

            public UniTask DistributeLineAsync(LineViewContext context, CancellationToken token) => UniTask.CompletedTask;

            public void FastenLineAsync()
            {
            }

            public UniTask OnTextFeedAsync(CancellationToken token) => UniTask.CompletedTask;
        }
    }
}
