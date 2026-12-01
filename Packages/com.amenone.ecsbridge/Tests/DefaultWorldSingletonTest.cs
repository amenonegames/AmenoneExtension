using NUnit.Framework;
using Unity.Entities;

namespace Amenone.EcsBridge.Tests
{
    public sealed class DefaultWorldSingletonTest : DefaultWorldFixture
    {
        [Test]
        public void Read_FirstTouchOfWorldWithoutSingleton_ShouldCreateWithInitialValue()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 7 });

            Assert.That(singleton.Read().Value, Is.EqualTo(7));
            Assert.That(EntityCountOf<TestValue>(DefaultWorld), Is.EqualTo(1));
        }

        [Test]
        public void Read_FirstTouchOfWorldWithSingleton_ShouldKeepExistingValue()
        {
            new DefaultWorldSingleton<TestValue>().Write(new TestValue { Value = 5 });

            var another = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });

            Assert.That(another.Read().Value, Is.EqualTo(5));
            Assert.That(EntityCountOf<TestValue>(DefaultWorld), Is.EqualTo(1));
        }

        [Test]
        public void Read_AfterWrite_ShouldReturnWrittenValue()
        {
            var singleton = new DefaultWorldSingleton<TestValue>();

            singleton.Write(new TestValue { Value = 3 });

            Assert.That(singleton.Read().Value, Is.EqualTo(3));
            Assert.That(EntityCountOf<TestValue>(DefaultWorld), Is.EqualTo(1));
        }

        [Test]
        public void Read_AfterRemove_ShouldThrow()
        {
            var singleton = new DefaultWorldSingleton<TestValue>();
            singleton.Prepare();

            singleton.Remove();

            AssertThrowsBecauseOfMissingSingleton(() => singleton.Read());
        }

        [Test]
        public void Read_WhenNotCreatingMissingAndMissing_ShouldThrowMissingSingleton()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);

            AssertThrowsBecauseOfMissingSingleton(() => singleton.Read());
        }

        [Test]
        public void Read_AfterDefaultWorldReplacedWhenNotCreatingMissing_ShouldThrowMissingSingleton()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);
            singleton.Write(new TestValue { Value = 5 });

            ReplaceDefaultWorld();

            AssertThrowsBecauseOfMissingSingleton(() => singleton.Read());
        }

        [Test]
        public void Read_WhenSeveralEntitiesHaveComponent_ShouldThrowSeveralEntities()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);
            CreateTwoEntitiesWithTestValue();

            AssertThrowsBecauseOfSeveralEntities(() => singleton.Read());
        }

        [Test]
        public void Write_WhenSeveralEntitiesHaveComponent_ShouldThrowSeveralEntities()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);
            CreateTwoEntitiesWithTestValue();

            AssertThrowsBecauseOfSeveralEntities(() => singleton.Write(new TestValue { Value = 1 }));
        }

        [Test]
        public void Remove_WhenSeveralEntitiesHaveComponent_ShouldThrowSeveralEntities()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);
            CreateTwoEntitiesWithTestValue();

            AssertThrowsBecauseOfSeveralEntities(() => singleton.Remove());
            Assert.That(EntityCountOf<TestValue>(DefaultWorld), Is.EqualTo(2));
        }

        [Test]
        public void Read_RightAfterJobWritesValue_ShouldReturnValueWrittenByJob()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Prepare();
            var writeSystem = DefaultWorld.CreateSystemManaged<TestValueWriteJobSystem>();
            writeSystem.ValueToWrite = 9;

            writeSystem.Update();

            Assert.That(singleton.Read().Value, Is.EqualTo(9));
        }

        [Test]
        public void Write_RightAfterJobWritesValue_ShouldOverwriteValueWrittenByJob()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Prepare();
            var writeSystem = DefaultWorld.CreateSystemManaged<TestValueWriteJobSystem>();
            writeSystem.ValueToWrite = 9;
            writeSystem.Update();

            singleton.Write(new TestValue { Value = 4 });

            Assert.That(singleton.Read().Value, Is.EqualTo(4));
        }

        [Test]
        public void Write_RightAfterJobReadsValue_ShouldWriteAfterJobReadPreviousValue()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Prepare();
            var readSystem = DefaultWorld.CreateSystemManaged<TestValueReadJobSystem>();
            readSystem.Update();

            singleton.Write(new TestValue { Value = 6 });

            Assert.That(readSystem.ReadValue, Is.EqualTo(1));
            Assert.That(singleton.Read().Value, Is.EqualTo(6));
        }

        [Test]
        public void Exists_WhenSeveralEntitiesHaveComponent_ShouldBeTrue()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);
            CreateTwoEntitiesWithTestValue();

            Assert.That(singleton.Exists(), Is.True);
        }

        [Test]
        public void Read_WhenComponentIsEnableable_ShouldThrowEnableableNotSupported()
        {
            var singleton = new DefaultWorldSingleton<TestEnableableValue>();

            Assert.That(() => singleton.Read(), Throws.InvalidOperationException.With.Message.Contains("is an enableable component"));
            Assert.That(EntityCountOf<TestEnableableValue>(DefaultWorld), Is.Zero);
        }

        [Test]
        public void Read_AfterFailingToFollowNewWorld_ShouldFollowNewWorldOnRetry()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Write(new TestValue { Value = 5 });
            var nextWorld = ReplaceDefaultWorld();

            nextWorld.EntityManager.BeginExclusiveEntityTransaction();
            Assert.That(() => singleton.Read(), Throws.InvalidOperationException);
            nextWorld.EntityManager.EndExclusiveEntityTransaction();

            Assert.That(singleton.Read().Value, Is.EqualTo(1));
            Assert.That(EntityCountOf<TestValue>(nextWorld), Is.EqualTo(1));
        }

        [Test]
        public void Write_AfterRemove_ShouldCreateSingletonAgain()
        {
            var singleton = new DefaultWorldSingleton<TestValue>();
            singleton.Prepare();
            singleton.Remove();

            singleton.Write(new TestValue { Value = 2 });

            Assert.That(singleton.Read().Value, Is.EqualTo(2));
        }

        [Test]
        public void Prepare_WhenMissing_ShouldCreateSingleton()
        {
            new DefaultWorldSingleton<TestValue>().Prepare();

            Assert.That(EntityCountOf<TestValue>(DefaultWorld), Is.EqualTo(1));
        }

        [Test]
        public void Exists_WhenNotCreatingMissing_ShouldBeFalse()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);

            Assert.That(singleton.Exists(), Is.False);
            Assert.That(EntityCountOf<TestValue>(DefaultWorld), Is.Zero);
        }

        [Test]
        public void Write_WhenNotCreatingMissing_ShouldCreateSingleton()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);

            singleton.Write(new TestValue { Value = 4 });

            Assert.That(singleton.Exists(), Is.True);
            Assert.That(singleton.Read().Value, Is.EqualTo(4));
        }

        [Test]
        public void Remove_WhenExists_ShouldDestroySingleton()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(createsWhenMissing: false);
            singleton.Write(new TestValue { Value = 4 });

            singleton.Remove();

            Assert.That(singleton.Exists(), Is.False);
        }

        [Test]
        public void Read_AfterDefaultWorldReplaced_ShouldFollowNewWorld()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Write(new TestValue { Value = 5 });
            var previousWorld = DefaultWorld;

            var nextWorld = ReplaceDefaultWorld();

            Assert.That(singleton.Read().Value, Is.EqualTo(1));
            Assert.That(EntityCountOf<TestValue>(nextWorld), Is.EqualTo(1));
            Assert.That(EntityCountOf<TestValue>(previousWorld), Is.EqualTo(1));
        }

        [Test]
        public void Read_AfterDefaultWorldDisposedAndReplaced_ShouldFollowNewWorld()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Write(new TestValue { Value = 5 });
            DefaultWorld.Dispose();

            ReplaceDefaultWorld();

            Assert.That(singleton.Read().Value, Is.EqualTo(1));
        }

        private static void CreateTwoEntitiesWithTestValue()
        {
            DefaultWorld.EntityManager.CreateEntity(ComponentType.ReadWrite<TestValue>());
            DefaultWorld.EntityManager.CreateEntity(ComponentType.ReadWrite<TestValue>());
        }

        private static void AssertThrowsBecauseOfMissingSingleton(TestDelegate code)
            => Assert.That(code, Throws.InvalidOperationException.With.Message.Contains("has no TestValue singleton"));

        private static void AssertThrowsBecauseOfSeveralEntities(TestDelegate code)
            => Assert.That(code, Throws.InvalidOperationException.With.Message.Contains("2 entities with TestValue"));
    }
}
