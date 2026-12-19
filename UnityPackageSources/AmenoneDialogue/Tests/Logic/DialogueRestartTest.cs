using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Identifier;
using LogicAbstract;
using MessagePipe;
using NUnit.Framework;
using Root.Abstract;
using RootContainer;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Yarn;
using Yarn.Unity;
using Object = UnityEngine.Object;

namespace Logic.Tests
{
    public sealed class DialogueRestartTest
    {
        private const string Script =
            "title: Start\n---\nHello\n<<pause_here>>\n-> Left\n    Chose left\n-> Right\n    Chose right\nWorld\n===\n" +
            "title: Other\n---\nOther first\nOther second\n===\n" +
            "title: Broken\n---\n<<jump {\"Missing\"}>>\n===\n";

        private static readonly string[] OtherNodeLines = { "Other first", "Other second" };

        private YarnProject _yarnProject;
        private CancellationTokenSource _dialogueLifetime;
        private IObjectResolver _container;
        private DialogueHolder _dialogue;
        private DialogueStateHolder _stateHolder;
        private StateMachineDriver _driver;
        private List<string> _deliveredLines;
        private IDisposable _lineCollection;
        private int _nodeEndCount;

        [SetUp]
        public void SetUp()
        {
            _yarnProject = CompiledYarnProject.Create(Script);
            _dialogueLifetime = new CancellationTokenSource();
            var builder = new ContainerBuilder();
            builder.RegisterDialogueMessaging();
            builder.RegisterInstance(_yarnProject);
            builder.RegisterInstance(new MemoryVariableStore()).As<IVariableStorage>();
            builder.RegisterInstance(new FixedTokenGettable(_dialogueLifetime.Token)).As<ITokenGettable>();
            builder.Register<DialogueFactory>(Lifetime.Singleton).As<IDialogueFactory>();
            builder.Register<DialogueFunctionLibrary>(Lifetime.Singleton);
            builder.Register<YarnDialogueStepper>(Lifetime.Singleton);
            _stateHolder = new DialogueStateHolder();
            builder.RegisterInstance(_stateHolder).As<IDialogueStateHolder>();
            builder.Register<DialogueHolder>(Lifetime.Singleton).AsSelf();
            _container = builder.Build();

            _dialogue = _container.Resolve<DialogueHolder>();
            _driver = new StateMachineDriver(_stateHolder, _dialogue, _container);
            _deliveredLines = new List<string>();
            _nodeEndCount = 0;
            _lineCollection = CollectLineTexts(_deliveredLines);
        }

        [TearDown]
        public void TearDown()
        {
            _lineCollection.Dispose();
            _driver.Dispose();
            _container.Dispose();
            _dialogueLifetime.Dispose();
            Object.DestroyImmediate(_yarnProject);
        }

        [Test]
        public void Start_AfterTheDialogueRanToTheEnd_ShouldReturnToDialogueStopAndRunTheNextNode()
        {
            _dialogue.Start("Start");
            Assert.That(_deliveredLines, Is.EqualTo(new[] { "Hello", "Chose left", "World" }));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
            _deliveredLines.Clear();

            _dialogue.Start("Other");

            Assert.That(_deliveredLines, Is.EqualTo(OtherNodeLines));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
        }

        [Test]
        public void DialogueComplete_NodeEndSubscribed_ShouldPublishNodeEndAfterReturningToDialogueStop()
        {
            var statesAtNodeEnd = new List<DialogueState>();
            using var nodeEnd = _container.Resolve<IAsyncSubscriber<NodeEnd>>().Subscribe((_, _) =>
            {
                statesAtNodeEnd.Add(_stateHolder.CurrentState);
                return UniTask.CompletedTask;
            });

            _dialogue.Start("Other");

            Assert.That(statesAtNodeEnd, Is.EqualTo(new[] { DialogueState.DialogueStop }));
        }

        [TestCase(DialogueState.VisualizingLine)]
        [TestCase(DialogueState.WaitingForTextFeed)]
        [TestCase(DialogueState.TextFeedHandling)]
        [TestCase(DialogueState.CommandRunning)]
        [TestCase(DialogueState.CommandComplete)]
        [TestCase(DialogueState.VisualizingOptions)]
        [TestCase(DialogueState.WaitingForOptionSelection)]
        [TestCase(DialogueState.SelectedOption)]
        public void Stop_InTheMiddleOfTheDialogue_ShouldReturnToDialogueStopAndRunTheNextNode(DialogueState pausedState)
        {
            _driver.PausedState = pausedState;
            _dialogue.Start("Start");
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(pausedState));

            _dialogue.Stop();
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
            _driver.PausedState = null;
            _deliveredLines.Clear();
            _dialogue.Start("Other");

            Assert.That(_deliveredLines, Is.EqualTo(OtherNodeLines));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
        }

        [Test]
        public void Stop_MidDialogue_ShouldPublishNodeEndOnce()
        {
            var nodeEndCount = 0;
            using var nodeEnd = _container.Resolve<IAsyncSubscriber<NodeEnd>>().Subscribe((_, _) =>
            {
                nodeEndCount++;
                return UniTask.CompletedTask;
            });
            _driver.PausedState = DialogueState.VisualizingLine;
            _dialogue.Start("Start");

            _dialogue.Stop();

            Assert.That(nodeEndCount, Is.EqualTo(1));
        }

        [Test]
        public void Start_FromNodeEndSubscriber_ShouldRunTheNextNode()
        {
            var startedFromNodeEnd = false;
            using var nodeEnd = _container.Resolve<IAsyncSubscriber<NodeEnd>>().Subscribe((_, _) =>
            {
                if (!startedFromNodeEnd)
                {
                    startedFromNodeEnd = true;
                    _dialogue.Start("Other");
                }
                return UniTask.CompletedTask;
            });

            _dialogue.Start("Start");

            Assert.That(_deliveredLines, Is.EqualTo(new[] { "Hello", "Chose left", "World", "Other first", "Other second" }));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
        }

        [Test]
        public void Start_FromNodeEndSubscriberDuringStop_ShouldRunTheNextNode()
        {
            var startedFromNodeEnd = false;
            using var nodeEnd = _container.Resolve<IAsyncSubscriber<NodeEnd>>().Subscribe((_, _) =>
            {
                if (!startedFromNodeEnd)
                {
                    startedFromNodeEnd = true;
                    _dialogue.Start("Other");
                }
                return UniTask.CompletedTask;
            });
            _driver.PausedState = DialogueState.VisualizingLine;
            _dialogue.Start("Start");
            _driver.PausedState = null;
            _deliveredLines.Clear();

            _dialogue.Stop();

            Assert.That(startedFromNodeEnd, Is.True);
            Assert.That(_deliveredLines, Is.EqualTo(OtherNodeLines));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
        }

        [Test]
        public void Start_TwiceFromNodeEndSubscriber_ShouldWarnAndRunOnlyTheFirstNode()
        {
            using var nodeEnd = StartOnFirstNodeEnd("Other", "Start");
            LogAssert.Expect(LogType.Warning, new Regex("is already waiting"));

            _dialogue.Start("Start");

            Assert.That(_deliveredLines, Is.EqualTo(new[] { "Hello", "Chose left", "World", "Other first", "Other second" }));
        }

        [Test]
        public void Start_FromNodeEndOfStopCalledInsideLineSubscriber_ShouldRunTheNextNodeFromItsFirstLine()
        {
            using var nodeEnd = StartOnFirstNodeEnd("Other");
            using var stopOnFirstLine = StopOnFirstLine();

            _dialogue.Start("Start");

            Assert.That(_deliveredLines, Is.EqualTo(new[] { "Hello", "Other first", "Other second" }));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
        }

        [Test]
        public void Start_MissingNodeFromNodeEndDuringStop_ShouldPublishDialogueFailedWithoutThrowing()
        {
            var failures = new List<DialogueFailed>();
            using var failure = _container.Resolve<IAsyncSubscriber<DialogueFailed>>().Subscribe((message, _) =>
            {
                failures.Add(message);
                return UniTask.CompletedTask;
            });
            using var nodeEnd = StartOnFirstNodeEnd("Missing");
            _driver.PausedState = DialogueState.VisualizingLine;
            _dialogue.Start("Start");
            LogAssert.Expect(LogType.Exception, new Regex("."));

            Assert.DoesNotThrow(() => _dialogue.Stop());

            Assert.That(failures.Count, Is.EqualTo(1));
        }

        [Test]
        public void Stop_TwiceAfterTheDialogueEnded_ShouldNotPublishNodeEnd()
        {
            _dialogue.Start("Other");
            using var nodeEnd = CountNodeEnd();

            _dialogue.Stop();
            _dialogue.Stop();

            Assert.That(_nodeEndCount, Is.Zero);
        }

        [Test]
        public void Stop_TwiceMidDialogue_ShouldPublishNodeEndOnce()
        {
            using var nodeEnd = CountNodeEnd();
            _driver.PausedState = DialogueState.VisualizingLine;
            _dialogue.Start("Start");

            _dialogue.Stop();
            _dialogue.Stop();

            Assert.That(_nodeEndCount, Is.EqualTo(1));
        }

        [Test]
        public void Start_WhileDialogueRunning_ShouldWarnAndKeepTheRunningNode()
        {
            _driver.PausedState = DialogueState.VisualizingLine;
            _dialogue.Start("Start");
            LogAssert.Expect(LogType.Warning, new Regex("Call Stop first"));

            _dialogue.Start("Other");
            _driver.PausedState = null;
            _driver.Raise(DialogueEvent.LineVisualizeFinish);

            Assert.That(_deliveredLines, Is.EqualTo(new[] { "Hello", "Chose left", "World" }));
        }

        [Test]
        public void Start_AfterTheVMThrewAndStop_ShouldRunTheOtherNodeThroughTheStateMachine()
        {
            LogAssert.Expect(LogType.Exception, new Regex("Missing"));
            _dialogue.Start("Broken");
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.VMRunning));

            _dialogue.Stop();
            _dialogue.Start("Other");

            Assert.That(_deliveredLines, Is.EqualTo(OtherNodeLines));
            Assert.That(_stateHolder.CurrentState, Is.EqualTo(DialogueState.DialogueStop));
        }

        private IDisposable StartOnFirstNodeEnd(params string[] nodeNames)
        {
            var hasStarted = false;
            return _container.Resolve<IAsyncSubscriber<NodeEnd>>().Subscribe((_, _) =>
            {
                if (hasStarted) return UniTask.CompletedTask;
                hasStarted = true;
                foreach (var nodeName in nodeNames) _dialogue.Start(nodeName);
                return UniTask.CompletedTask;
            });
        }

        private IDisposable StopOnFirstLine()
        {
            var hasStopped = false;
            return _container.Resolve<IAsyncSubscriber<DialogueLineEventMessage>>().Subscribe((_, _) =>
            {
                if (hasStopped) return UniTask.CompletedTask;
                hasStopped = true;
                _dialogue.Stop();
                return UniTask.CompletedTask;
            });
        }

        private IDisposable CountNodeEnd() =>
            _container.Resolve<IAsyncSubscriber<NodeEnd>>().Subscribe((_, _) =>
            {
                _nodeEndCount++;
                return UniTask.CompletedTask;
            });

        private IDisposable CollectLineTexts(List<string> deliveredLines)
        {
            var lineTexts = CompiledYarnProject.LineTexts(Script);
            return _container.Resolve<IAsyncSubscriber<DialogueLineEventMessage>>().Subscribe((message, _) =>
            {
                deliveredLines.Add(lineTexts[message.Context.LineData.LineId]);
                return UniTask.CompletedTask;
            });
        }

        private sealed class StateMachineDriver : IDisposable
        {
            private const int FirstOptionIndex = 0;

            private readonly DialogueStateHolder _stateHolder;
            private readonly DialogueHolder _dialogue;
            private readonly Queue<DialogueEvent> _pendingEvents = new();
            private readonly IDisposable _subscriptions;
            private bool _isHandling;

            public StateMachineDriver(DialogueStateHolder stateHolder, DialogueHolder dialogue, IObjectResolver resolver)
            {
                _stateHolder = stateHolder;
                _dialogue = dialogue;
                _subscriptions = DisposableBag.Create(
                    Subscribe<DialogueEventMessage>(resolver, message => message.ev),
                    Subscribe<DialogueLineEventMessage>(resolver, message => message.ev),
                    Subscribe<DialogueOptionEventMessage>(resolver, message => message.ev),
                    Subscribe<DialogueCommandEventMessage>(resolver, message => message.ev));
            }

            public DialogueState? PausedState { get; set; }

            public void Dispose() => _subscriptions.Dispose();

            // Yarn の Continue の中から次の Continue を呼ばないよう、出来事は溜めてから順に処理する
            public void Raise(DialogueEvent dialogueEvent)
            {
                if (dialogueEvent == DialogueEvent.StopDialogue)
                {
                    DropPendingEventsAndStop();
                    return;
                }

                _pendingEvents.Enqueue(dialogueEvent);
                if (_isHandling) return;
                _isHandling = true;
                try
                {
                    while (_pendingEvents.Count > 0) Handle(_pendingEvents.Dequeue());
                }
                finally
                {
                    _isHandling = false;
                }
            }

            private void DropPendingEventsAndStop()
            {
                _pendingEvents.Clear();
                Handle(DialogueEvent.StopDialogue);
            }

            private IDisposable Subscribe<TMessage>(IObjectResolver resolver, Func<TMessage, DialogueEvent> eventOf) =>
                resolver.Resolve<IAsyncSubscriber<TMessage>>().Subscribe((message, _) =>
                {
                    Raise(eventOf(message));
                    return UniTask.CompletedTask;
                });

            private void Handle(DialogueEvent dialogueEvent)
            {
                if (!_stateHolder.CanTransition(dialogueEvent, out var nextState)) return;
                _stateHolder.Transition(nextState);
                if (nextState != PausedState) Enter(nextState);
            }

            private void Enter(DialogueState state)
            {
                switch (state)
                {
                    case DialogueState.VMRunning:
                        _dialogue.Continue();
                        break;
                    case DialogueState.VisualizingLine:
                        Raise(DialogueEvent.LineVisualizeFinish);
                        break;
                    case DialogueState.WaitingForTextFeed:
                        Raise(DialogueEvent.TextFeedProvided);
                        break;
                    case DialogueState.TextFeedHandling:
                        Raise(DialogueEvent.TextFeedHandleFinish);
                        break;
                    case DialogueState.VisualizingOptions:
                        Raise(DialogueEvent.OptionsVisualizeFinish);
                        break;
                    case DialogueState.WaitingForOptionSelection:
                        Raise(DialogueEvent.OptionSelected);
                        break;
                    case DialogueState.SelectedOption:
                        _dialogue.NotifyOptionSelected(FirstOptionIndex);
                        Raise(DialogueEvent.ContinueRequested);
                        break;
                    case DialogueState.CommandRunning:
                        Raise(DialogueEvent.CommandExecuteFinish);
                        break;
                    case DialogueState.CommandComplete:
                        Raise(DialogueEvent.ContinueRequested);
                        break;
                }
            }
        }

        private sealed class FixedTokenGettable : ITokenGettable
        {
            private readonly CancellationToken _token;

            public FixedTokenGettable(CancellationToken token) => _token = token;

            public CancellationToken Get() => _token;
        }
    }
}
