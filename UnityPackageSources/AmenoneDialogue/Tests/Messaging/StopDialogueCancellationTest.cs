using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Identifier;
using LogicAbstract;
using MessagePipe;
using NUnit.Framework;
using Presenter.DialogueState.Base;
using Presenter.DialogueState.Handlers;
using RootContainer;
using UnityEngine.TestTools;
using VContainer;
using ViewAbstract;

namespace Messaging.Tests
{
    public sealed class StopDialogueCancellationTest
    {
        private const int WaitLimitMilliseconds = 5000;

        private IObjectResolver _root;
        private DialogueStateQueue _queue;
        private RecordingStateHolder _stateHolder;
        private RecordingOptionDistributable _optionDistributable;
        private List<InputState> _publishedInputStates;
        private IDisposable _inputStateSubscription;

        [SetUp]
        public void SetUp()
        {
            var rootBuilder = new ContainerBuilder();
            rootBuilder.RegisterDialogueMessaging();
            _root = rootBuilder.Build();
            _queue = new DialogueStateQueue();
            _stateHolder = new RecordingStateHolder();
            _optionDistributable = new RecordingOptionDistributable();
            _publishedInputStates = new List<InputState>();
            _inputStateSubscription = _root.Resolve<IAsyncSubscriber<InputStateMessage>>().Subscribe((message, _) =>
            {
                _publishedInputStates.Add(message.inputState);
                return UniTask.CompletedTask;
            });
        }

        [TearDown]
        public void TearDown()
        {
            _inputStateSubscription.Dispose();
            _queue.Dispose();
            _root.Dispose();
        }

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator CancelEnqueuedActions_ActionRunning_ShouldCancelTheTokenItReceived() => UniTask.ToCoroutine(async () =>
        {
            var receivedToken = default(CancellationToken);
            var running = _queue.EnqueueAsync(token =>
            {
                receivedToken = token;
                return UniTask.Never(token);
            });

            _queue.CancelEnqueuedActions();
            var isCanceled = await running.SuppressCancellationThrow();

            Assert.That(receivedToken.IsCancellationRequested, Is.True);
            Assert.That(isCanceled, Is.True);
            LogAssert.NoUnexpectedReceived();
        });

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator CancelEnqueuedActions_ActionWaitingForItsTurn_ShouldNotRunIt() => UniTask.ToCoroutine(async () =>
        {
            var runningFinish = new UniTaskCompletionSource();
            var running = _queue.EnqueueAsync(() => runningFinish.Task);
            var hasWaitingRun = false;
            var waiting = _queue.EnqueueAsync(() =>
            {
                hasWaitingRun = true;
                return UniTask.CompletedTask;
            });

            _queue.CancelEnqueuedActions();
            runningFinish.TrySetResult();
            await UniTask.WhenAll(running, waiting);

            Assert.That(hasWaitingRun, Is.False);
            LogAssert.NoUnexpectedReceived();
        });

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator CancelEnqueuedActions_ActionEnqueuedAfterwards_ShouldRunIt() => UniTask.ToCoroutine(async () =>
        {
            _queue.CancelEnqueuedActions();
            var hasRun = false;

            await _queue.EnqueueAsync(() =>
            {
                hasRun = true;
                return UniTask.CompletedTask;
            });

            Assert.That(hasRun, Is.True);
        });

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator HandleAsync_AnotherStateEntering_ShouldStopWithoutWaitingAndCancelTheEnteringState() => UniTask.ToCoroutine(async () =>
        {
            var entering = _queue.EnqueueAsync(token => UniTask.Never(token));
            var handler = CreateHandler();

            var stopping = handler.HandleAsync(CancellationToken.None);
            Assert.That(_stateHolder.Transitions, Is.EqualTo(new[] { Identifier.DialogueState.DialogueStop }));
            await stopping;
            var isEnteringCanceled = await entering.SuppressCancellationThrow();

            Assert.That(isEnteringCanceled, Is.True);
            Assert.That(_optionDistributable.ClearCount, Is.EqualTo(1));
            Assert.That(_publishedInputStates, Is.EqualTo(new[] { InputState.NoAction }));
            LogAssert.NoUnexpectedReceived();
        });

        [UnityTest, Timeout(WaitLimitMilliseconds)]
        public IEnumerator HandleAsync_CancelingTheQueueThrows_ShouldStillStopAndClearTheView() => UniTask.ToCoroutine(async () =>
        {
            var entering = _queue.EnqueueAsync(token =>
            {
                token.Register(() => throw new InvalidOperationException("thrown by a cancellation callback"));
                return UniTask.Never(token);
            });
            var handler = CreateHandler();
            Exception thrown = null;

            try
            {
                await handler.HandleAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                thrown = exception;
            }
            await entering.SuppressCancellationThrow();

            Assert.That(thrown, Is.InstanceOf<AggregateException>());
            Assert.That(_stateHolder.Transitions, Is.EqualTo(new[] { Identifier.DialogueState.DialogueStop }));
            Assert.That(_optionDistributable.ClearCount, Is.EqualTo(1));
            Assert.That(_publishedInputStates, Is.EqualTo(new[] { InputState.NoAction }));
        });

        private StopDialogueHandler CreateHandler() => new(
            _stateHolder,
            _queue,
            _root.Resolve<IAsyncPublisher<InputStateMessage>>(),
            _optionDistributable);

        private sealed class RecordingStateHolder : IDialogueStateHolder
        {
            public List<Identifier.DialogueState> Transitions { get; } = new();

            public Identifier.DialogueState CurrentState { get; private set; } = Identifier.DialogueState.VisualizingLine;

            public bool CanTransition(DialogueEvent trigger, out Identifier.DialogueState nextState)
            {
                nextState = CurrentState;
                return false;
            }

            public bool CanHandleInterrupt(DialogueInterruptEvent interruptEvent) => false;

            public void Transition(Identifier.DialogueState state)
            {
                CurrentState = state;
                Transitions.Add(state);
            }
        }

        private sealed class RecordingOptionDistributable : IOptionDistributable
        {
            public int ClearCount { get; private set; }

            public UniTask DistributeOptionAsync(OptionViewContext context, CancellationToken cancellationToken) => UniTask.CompletedTask;

            public UniTask ClearOptionsAsync(int selectedIndex, CancellationToken cancellationToken)
            {
                ClearCount++;
                return UniTask.CompletedTask;
            }
        }
    }
}
