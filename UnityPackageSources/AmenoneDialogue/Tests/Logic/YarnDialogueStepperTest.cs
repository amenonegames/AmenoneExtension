using System;
using System.Collections.Generic;
using System.Linq;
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
using Yarn.Compiler;
using Yarn.Unity;
using IActionRegistration = LogicAbstract.IActionRegistration;
using Object = UnityEngine.Object;
using Types = Yarn.Types;

namespace Logic.Tests
{
    public sealed class YarnDialogueStepperTest
    {
        private const string Script =
            "title: Start\n---\nHello\n<<wait 1>>\n-> First\n    Chose first\n-> Second\n    Chose second\nWorld\n===\n" +
            "title: Functions\n---\nDoubled {double_it(21)}\nRounded {round(2.6)}\n===\n" +
            "title: Typed\n---\nSum {add_int(2, 3)}\n<<if negate(false)>>\nNegated\n<<endif>>\nShout {shout(\"hi\")}\n===\n" +
            "title: Mismatch\n---\nMismatch {mismatch(1)}\n===\n" +
            "title: NotConvertible\n---\nVector {vector(1)}\n===\n" +
            "title: Thrower\n---\nThrower {thrower(1)}\n===\n" +
            "title: Visit\n---\n<<if visited(\"Plain\")>>\nPlain was visited\n<<else>>\nPlain was not visited\n<<endif>>\n===\n" +
            "title: Plain\n---\nPlain line\n===\n" +
            "title: JumpFrom\n---\nBefore jump\n<<jump JumpTo>>\n===\n" +
            "title: JumpTo\n---\nAfter jump\n===\n" +
            "title: DetourFrom\n---\nBefore detour\n<<detour DetourTo>>\nAfter detour\n===\n" +
            "title: DetourTo\n---\nInside detour\n===\n" +
            "title: Broken\n---\n<<jump {\"Missing\"}>>\n===\n";

        private const string DoubleFunctionName = "double_it";
        private const int FirstOptionIndex = 0;
        private const int SecondOptionIndex = 1;
        private const int MissingOptionIndex = 5;

        private static readonly Declaration[] FunctionDeclarations =
        {
            CompiledYarnProject.Function(DoubleFunctionName, Types.Number, Types.Number),
            CompiledYarnProject.Function("add_int", Types.Number, Types.Number, Types.Number),
            CompiledYarnProject.Function("negate", Types.Boolean, Types.Boolean),
            CompiledYarnProject.Function("shout", Types.String, Types.String),
            CompiledYarnProject.Function("mismatch", Types.Number, Types.Number),
            CompiledYarnProject.Function("vector", Types.Number, Types.Number),
            CompiledYarnProject.Function("thrower", Types.Number, Types.Number),
        };

        private readonly List<object> _received = new();
        private YarnProject _yarnProject;
        private Dictionary<string, string> _lineTexts;
        private CancellationTokenSource _dialogueLifetime;
        private IObjectResolver _root;
        private IObjectResolver _container;
        private DialogueHolder _dialogue;
        private YarnDialogueStepper _stepper;
        private IActionRegistration _actions;
        private IDisposable _recording;

        public enum WaitingPoint
        {
            Line,
            Command,
            Options,
            FirstContinue,
            AfterTheVMThrew,
        }

        [SetUp]
        public void SetUp()
        {
            _received.Clear();
            _yarnProject = CompiledYarnProject.Create(Script, FunctionDeclarations);
            _lineTexts = CompiledYarnProject.LineTexts(Script, FunctionDeclarations);
            _dialogueLifetime = new CancellationTokenSource();
            var rootBuilder = new ContainerBuilder();
            rootBuilder.RegisterDialogueMessaging();
            rootBuilder.RegisterInstance(new FixedTokenGettable(_dialogueLifetime.Token)).As<ITokenGettable>();
            _root = rootBuilder.Build();
            _container = _root.CreateScope(builder =>
            {
                builder.RegisterInstance(_yarnProject);
                builder.RegisterInstance(new MemoryVariableStore()).As<IVariableStorage>();
                builder.Register<DialogueFactory>(Lifetime.Singleton).As<IDialogueFactory>();
                builder.Register<DialogueFunctionLibrary>(Lifetime.Singleton);
                builder.Register<YarnDialogueStepper>(Lifetime.Singleton);
                builder.Register<DialogueStateHolder>(Lifetime.Singleton).As<IDialogueStateHolder>();
                builder.Register<DialogueHolder>(Lifetime.Singleton).AsSelf();
                builder.Register<CommandDispatcher>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<ActionRegistration>(Lifetime.Singleton).As<IActionRegistration>();
            });
            _dialogue = _container.Resolve<DialogueHolder>();
            _stepper = _container.Resolve<YarnDialogueStepper>();
            _actions = _container.Resolve<IActionRegistration>();
            _recording = DisposableBag.Create(
                Record<NodeStart>(),
                Record<DialogueLineEventMessage>(),
                Record<DialogueCommandEventMessage>(),
                Record<DialogueOptionEventMessage>(),
                Record<DialogueEventMessage>(),
                Record<NodeEnd>(),
                Record<DialogueFailed>());
        }

        [TearDown]
        public void TearDown()
        {
            _recording.Dispose();
            _container.Dispose();
            _root.Dispose();
            _dialogueLifetime.Dispose();
            Object.DestroyImmediate(_yarnProject);
        }

        [Test]
        public void Continue_ScriptRunToEnd_ShouldPublishEachStepBeforeReturning()
        {
            _dialogue.Start("Start");
            Assert.That(_received, Is.EqualTo(new object[] { new NodeStart(new NodeStartContext("Start")), Event(DialogueEvent.StartDialogue) }));

            Assert.That(ContinueAndCollect(), Is.EqualTo(new[] { typeof(DialogueLineEventMessage) }));
            Assert.That(ContinueAndCollect(), Is.EqualTo(new[] { typeof(DialogueCommandEventMessage) }));
            Assert.That(ContinueAndCollect(), Is.EqualTo(new[] { typeof(DialogueOptionEventMessage) }));
            _dialogue.NotifyOptionSelected(FirstOptionIndex);
            Assert.That(ContinueAndCollect(), Is.EqualTo(new[] { typeof(DialogueLineEventMessage) }));
            Assert.That(ContinueAndCollect(), Is.EqualTo(new[] { typeof(DialogueLineEventMessage) }));
            Assert.That(ContinueAndCollect(), Is.EqualTo(new[] { typeof(DialogueEventMessage), typeof(NodeEnd) }));

            Assert.That(Lines(), Is.EqualTo(new[] { "Hello", "Chose first", "World" }));
            Assert.That(Single<DialogueCommandEventMessage>().Context.CommandText, Is.EqualTo("wait 1"));
            Assert.That(Single<DialogueOptionEventMessage>().Context.OptionData.Length, Is.EqualTo(2));
            Assert.That(_received.OfType<DialogueEventMessage>().Last(), Is.EqualTo(Event(DialogueEvent.StopDialogue)));
            AssertDialogueTaskEnded();
        }

        [Test]
        public void Continue_AcrossJump_ShouldPublishNodeStartPerNodeAndNodeEndOnceAtTheEnd()
        {
            RunToEnd("JumpFrom");

            Assert.That(NodeStartNames(), Is.EqualTo(new[] { "JumpFrom", "JumpTo" }));
            Assert.That(Lines(), Is.EqualTo(new[] { "Before jump", "After jump" }));
            Assert.That(_received.OfType<NodeEnd>().Count(), Is.EqualTo(1));
            Assert.That(_received.Last(), Is.TypeOf<NodeEnd>());
        }

        [Test]
        public void Continue_AcrossDetour_ShouldPublishNodeStartOnEachEntryAndNodeEndOnceAtTheEnd()
        {
            RunToEnd("DetourFrom");

            Assert.That(NodeStartNames(), Is.EqualTo(new[] { "DetourFrom", "DetourTo", "DetourFrom" }), "detour から戻る時も、Yarn は戻り先のノードの HandleNodeStart を呼ぶ");
            Assert.That(Lines(), Is.EqualTo(new[] { "Before detour", "Inside detour", "After detour" }));
            Assert.That(_received.OfType<NodeEnd>().Count(), Is.EqualTo(1));
            Assert.That(_received.Last(), Is.TypeOf<NodeEnd>());
        }

        [TestCase(typeof(DialogueLineEventMessage), 0)]
        [TestCase(typeof(DialogueCommandEventMessage), 1)]
        [TestCase(typeof(DialogueOptionEventMessage), 2)]
        public void Stop_WhileWaiting_ShouldPublishStopDialogueTwiceThenNodeEndOnceWithoutException(Type waitingMessage, int continuesAfterFirstLine)
        {
            StartAndContinue("Start");
            for (var i = 0; i < continuesAfterFirstLine; i++) _dialogue.Continue();
            Assert.That(_received.Last().GetType(), Is.EqualTo(waitingMessage));
            _received.Clear();

            Assert.DoesNotThrow(_dialogue.Stop);

            Assert.That(_received, Is.EqualTo(new object[] { Event(DialogueEvent.StopDialogue), Event(DialogueEvent.StopDialogue), new NodeEnd() }),
                "DialogueHolder.Stop と会話の完了の両方が StopDialogue を出す（2.2.3 と同じ）");
            AssertDialogueTaskEnded();
        }

        [Test]
        public void Stop_WhenNoDialogueIsRunning_ShouldPublishNothing()
        {
            _dialogue.Stop();

            Assert.That(_received, Is.Empty);
        }

        [Test]
        public void NotifyOptionSelected_ThenContinue_ShouldRunTheChosenBranch()
        {
            ContinueToOptions();

            _dialogue.NotifyOptionSelected(SecondOptionIndex);
            _dialogue.Continue();

            Assert.That(Lines().Last(), Is.EqualTo("Chose second"));
        }

        [Test]
        public void NotifyOptionSelected_Twice_ShouldUseTheLaterOne()
        {
            ContinueToOptions();

            _dialogue.NotifyOptionSelected(FirstOptionIndex);
            _dialogue.NotifyOptionSelected(SecondOptionIndex);
            _dialogue.Continue();

            Assert.That(Lines().Last(), Is.EqualTo("Chose second"));
        }

        [Test]
        public void NotifyOptionSelected_IdNotOffered_ShouldBeIgnoredAndAValidIdShouldStillWork()
        {
            ContinueToOptions();
            _received.Clear();
            LogAssert.Expect(LogType.Warning, new Regex($@"NotifyOptionSelected\({MissingOptionIndex}\) ignored"));
            LogAssert.Expect(LogType.Warning, new Regex("no option has been selected"));

            _dialogue.NotifyOptionSelected(MissingOptionIndex);
            _dialogue.Continue();
            Assert.That(_received, Is.Empty);
            _dialogue.NotifyOptionSelected(SecondOptionIndex);
            _dialogue.Continue();

            Assert.That(Lines(), Is.EqualTo(new[] { "Chose second" }));
            Assert.That(_received.OfType<DialogueFailed>(), Is.Empty);
        }

        [Test]
        public void Start_RightAfterStop_ShouldDeliverTheFirstLineAgain()
        {
            StartAndContinue("Start");
            _dialogue.Continue();
            _dialogue.Stop();
            _received.Clear();

            StartAndContinue("Start");

            Assert.That(Lines(), Is.EqualTo(new[] { "Hello" }));
            Assert.That(_received.OfType<DialogueFailed>(), Is.Empty);
        }

        [Test]
        public void Continue_BetweenDialogues_ShouldNotAdvanceTheNextDialogue()
        {
            StartAndContinue("Start");
            _dialogue.Stop();
            LogAssert.Expect(LogType.Warning, new Regex("Continue ignored"));
            _dialogue.Continue();
            _received.Clear();

            StartAndContinue("Start");

            Assert.That(_received.Last(), Is.TypeOf<DialogueLineEventMessage>());
            Assert.That(Lines(), Is.EqualTo(new[] { "Hello" }));
        }

        [Test]
        public void NotifyOptionSelected_InThePreviousDialogue_ShouldNotSelectAnOptionInTheNext()
        {
            ContinueToOptions();
            _dialogue.NotifyOptionSelected(SecondOptionIndex);
            _dialogue.Stop();
            ContinueToOptions();
            _received.Clear();
            LogAssert.Expect(LogType.Warning, new Regex("no option has been selected"));

            _dialogue.Continue();
            Assert.That(_received, Is.Empty);
            _dialogue.NotifyOptionSelected(FirstOptionIndex);
            _dialogue.Continue();

            Assert.That(Lines(), Is.EqualTo(new[] { "Chose first" }));
        }

        [Test]
        public void Start_WhileTheVMWaitsInDialogueStop_ShouldWarnWithoutTheStateName()
        {
            StartAndContinue("Start");
            LogAssert.Expect(LogType.Warning, new Regex("is waiting for a line, options or a command. Call Stop first"));

            _dialogue.Start("Plain");

            Assert.That(Lines(), Is.EqualTo(new[] { "Hello" }));
        }

        [Test]
        public void RegisteredFunction_CalledFromScript_ShouldPassItsResultToTheLine()
        {
            _actions.AddFunction<float, float>(DoubleFunctionName, value => value * 2);

            StartAndContinue("Functions");

            Assert.That(Single<DialogueLineEventMessage>().Context.LineData.Substitutions, Is.EqualTo(new[] { "42" }));
        }

        [Test]
        public void RegisteredFunction_RegisteredAgain_ShouldUseTheLaterOne()
        {
            _actions.AddFunction<float, float>(DoubleFunctionName, value => value * 2);
            _actions.AddFunction<float, float>(DoubleFunctionName, value => value * 3);

            StartAndContinue("Functions");

            Assert.That(Single<DialogueLineEventMessage>().Context.LineData.Substitutions, Is.EqualTo(new[] { "63" }));
        }

        [Test]
        public void RegisteredFunction_Removed_ShouldFailTheDialogueNamingTheFunction()
        {
            _actions.AddFunction<float, float>(DoubleFunctionName, value => value * 2);
            _actions.RemoveFunction(DoubleFunctionName);
            LogAssert.Expect(LogType.Exception, new Regex(DoubleFunctionName));

            StartAndContinue("Functions");

            Assert.That(_received.OfType<DialogueFailed>().Count(), Is.EqualTo(1));
            Assert.That(_received.OfType<DialogueLineEventMessage>(), Is.Empty);
        }

        [Test]
        public void RegisteredFunctions_TakingIntBoolAndString_ShouldReceiveConvertedArguments()
        {
            _actions.AddFunction<int, int, int>("add_int", (left, right) => left + right);
            _actions.AddFunction<bool, bool>("negate", value => !value);
            _actions.AddFunction<string, string>("shout", text => text.ToUpperInvariant());

            RunToEnd("Typed");

            Assert.That(Lines(), Is.EqualTo(new[] { "Sum {0}", "Negated", "Shout {0}" }));
            Assert.That(_received.OfType<DialogueLineEventMessage>().Select(message => message.Context.LineData.Substitutions.SingleOrDefault()),
                Is.EqualTo(new[] { "5", null, "HI" }));
            Assert.That(_received.OfType<DialogueFailed>(), Is.Empty);
        }

        [Test]
        public void RegisteredFunction_WithADifferentArgumentCount_ShouldFailTheDialogueNamingTheFunction()
        {
            _actions.AddFunction<float, float, float>("mismatch", (left, right) => left + right);
            LogAssert.Expect(LogType.Exception, new Regex("'mismatch' expects 2 arguments"));

            StartAndContinue("Mismatch");

            Assert.That(_received.OfType<DialogueFailed>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void RegisteredFunction_ReturningANonConvertibleValue_ShouldFailTheDialogueNamingTheFunction()
        {
            _actions.AddFunction<float, Vector2>("vector", value => new Vector2(value, value));
            LogAssert.Expect(LogType.Exception, new Regex("'vector' returned Vector2"));

            StartAndContinue("NotConvertible");

            Assert.That(_received.OfType<DialogueFailed>().Count(), Is.EqualTo(1));
        }

        [Test]
        public void RegisteredFunction_Throwing_ShouldFailTheDialogueOnceAndAllowStopThenStart()
        {
            _actions.AddFunction<float, float>("thrower", _ => throw new InvalidOperationException("thrown inside the function"));
            LogAssert.Expect(LogType.Exception, new Regex("thrown inside the function"));
            StartAndContinue("Thrower");
            Assert.That(_received.OfType<DialogueFailed>().Count(), Is.EqualTo(1));
            Assert.That(_received.OfType<DialogueFailed>().Single().Exception, Is.TypeOf<InvalidOperationException>());

            _dialogue.Stop();
            _received.Clear();
            StartAndContinue("Start");

            Assert.That(Lines(), Is.EqualTo(new[] { "Hello" }));
            Assert.That(_received.OfType<DialogueFailed>(), Is.Empty);
        }

        [Test]
        public void StandardLibraryFunction_CalledFromScript_ShouldPassItsResultToTheLine()
        {
            _actions.AddFunction<float, float>(DoubleFunctionName, value => value * 2);
            StartAndContinue("Functions");
            _received.Clear();

            _dialogue.Continue();

            Assert.That(Single<DialogueLineEventMessage>().Context.LineData.Substitutions, Is.EqualTo(new[] { "3" }));
        }

        [Test]
        public void VisitedFunction_BeforeTheNodeRan_ShouldBeFalse()
        {
            StartAndContinue("Visit");

            Assert.That(Lines(), Is.EqualTo(new[] { "Plain was not visited" }));
        }

        [Test]
        public void VisitedFunction_AfterTheNodeRanToTheEnd_ShouldBeTrue()
        {
            RunToEnd("Visit");
            RunToEnd("Plain");
            _received.Clear();

            StartAndContinue("Visit");

            Assert.That(Lines(), Is.EqualTo(new[] { "Plain was visited" }));
        }

        [Test]
        public void ScopeTokenCancelled_ShouldEndTheDialogueWithoutPublishing([Values] WaitingPoint waitingPoint)
        {
            AdvanceTo(waitingPoint);
            _received.Clear();

            _dialogueLifetime.Cancel();

            AssertEndedQuietlyAndIgnoresLaterCalls();
        }

        [Test]
        public void ScopeDisposed_ShouldEndTheDialogueWithoutPublishing([Values] WaitingPoint waitingPoint)
        {
            AdvanceTo(waitingPoint);
            _received.Clear();

            _container.Dispose();

            AssertEndedQuietlyAndIgnoresLaterCalls();
        }

        [Test]
        public void Dispose_Twice_ShouldNotThrow()
        {
            StartAndContinue("Start");

            Assert.DoesNotThrow(() =>
            {
                _stepper.Dispose();
                _stepper.Dispose();
            });
            AssertDialogueTaskEnded();
        }

        private void AdvanceTo(WaitingPoint waitingPoint)
        {
            switch (waitingPoint)
            {
                case WaitingPoint.Line:
                    StartAndContinue("Start");
                    break;
                case WaitingPoint.Command:
                    StartAndContinue("Start");
                    _dialogue.Continue();
                    break;
                case WaitingPoint.Options:
                    ContinueToOptions();
                    break;
                case WaitingPoint.FirstContinue:
                    _dialogue.Start("Start");
                    break;
                case WaitingPoint.AfterTheVMThrew:
                    LogAssert.Expect(LogType.Exception, new Regex("Missing"));
                    StartAndContinue("Broken");
                    Assert.That(_received.OfType<DialogueFailed>().Count(), Is.EqualTo(1));
                    break;
            }
        }

        private void AssertEndedQuietlyAndIgnoresLaterCalls()
        {
            AssertDialogueTaskEnded();
            Assert.DoesNotThrow(CallEveryEntryPoint);
            AssertDialogueTaskEnded();
            Assert.That(_received, Is.Empty);
        }

        private void CallEveryEntryPoint()
        {
            _dialogue.Continue();
            _dialogue.NotifyOptionSelected(FirstOptionIndex);
            _dialogue.Stop();
            _dialogue.Start("Start");
            _dialogue.Continue();
        }

        private void AssertDialogueTaskEnded()
        {
            Assert.That(_stepper.HasOpenDialogue, Is.False);
            Assert.That(_stepper.IsEnding, Is.False);
        }

        private void StartAndContinue(string nodeName)
        {
            _dialogue.Start(nodeName);
            _dialogue.Continue();
        }

        private void ContinueToOptions()
        {
            StartAndContinue("Start");
            _dialogue.Continue();
            _dialogue.Continue();
        }

        private void RunToEnd(string nodeName)
        {
            StartAndContinue(nodeName);
            while (_stepper.HasOpenDialogue) _dialogue.Continue();
        }

        private Type[] ContinueAndCollect()
        {
            var receivedBefore = _received.Count;
            _dialogue.Continue();
            return _received.Skip(receivedBefore).Select(message => message.GetType()).ToArray();
        }

        private string[] Lines() =>
            _received.OfType<DialogueLineEventMessage>().Select(message => _lineTexts[message.Context.LineData.LineId]).ToArray();

        private string[] NodeStartNames() => _received.OfType<NodeStart>().Select(message => message.Context.NodeName).ToArray();

        private static DialogueEventMessage Event(DialogueEvent dialogueEvent) => new(dialogueEvent);

        private IDisposable Record<T>() =>
            _root.Resolve<IAsyncSubscriber<T>>().Subscribe((message, _) =>
            {
                _received.Add(message);
                return UniTask.CompletedTask;
            });

        private T Single<T>() => _received.OfType<T>().Single();

        private sealed class FixedTokenGettable : ITokenGettable
        {
            private readonly CancellationToken _token;

            public FixedTokenGettable(CancellationToken token) => _token = token;

            public CancellationToken Get() => _token;
        }
    }
}
