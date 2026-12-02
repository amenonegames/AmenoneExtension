using System;
using NUnit.Framework;
using Unity.Entities;

namespace Amenone.EcsBridge.Tests
{
    public sealed class DefaultWorldResetTest : DefaultWorldFixture
    {
        [Test]
        public void Reset_WhenDefaultWorldExists_ShouldDisposeItAndCreateAnotherDefaultWorld()
        {
            var previousWorld = DefaultWorld;

            new DefaultWorldReset().Reset();
            var recreatedWorld = DefaultWorld;
            DisposeOnTearDown(recreatedWorld);

            Assert.That(previousWorld.IsCreated, Is.False);
            Assert.That(recreatedWorld, Is.Not.Null.And.Not.SameAs(previousWorld));
            Assert.That(recreatedWorld.IsCreated, Is.True);
        }

        [Test]
        public void Read_AfterReset_ShouldFollowRecreatedWorld()
        {
            var singleton = new DefaultWorldSingleton<TestValue>(new TestValue { Value = 1 });
            singleton.Write(new TestValue { Value = 5 });

            new DefaultWorldReset().Reset();
            DisposeOnTearDown(DefaultWorld);

            Assert.That(singleton.Read().Value, Is.EqualTo(1));
        }

        [Test]
        public void Reset_DuringSystemUpdate_ShouldThrowAndKeepDefaultWorldInPlayerLoop()
        {
            var world = DefaultWorld;
            var resettingSystem = CreateResettingSystemInPlayerLoop(world);

            resettingSystem.Update();

            Assert.That(DefaultWorld, Is.SameAs(world));
            Assert.That(world.IsCreated, Is.True);
            Assert.That(ScriptBehaviourUpdateOrder.IsWorldInCurrentPlayerLoop(world), Is.True);
            Assert.That(resettingSystem.ResetException, Is.InstanceOf<InvalidOperationException>()
                .With.Message.Contains("while a system in the default world is updating")
                .And.InnerException.InstanceOf<ArgumentException>());
        }

        [Test]
        public void Reset_OutsideSystemUpdateAfterResetDuringUpdateFailed_ShouldRecreateDefaultWorld()
        {
            var world = DefaultWorld;
            CreateResettingSystemInPlayerLoop(world).Update();

            new DefaultWorldReset().Reset();
            var recreatedWorld = DefaultWorld;
            DisposeOnTearDown(recreatedWorld);

            Assert.That(world.IsCreated, Is.False);
            Assert.That(recreatedWorld, Is.Not.SameAs(world));
            Assert.That(ScriptBehaviourUpdateOrder.IsWorldInCurrentPlayerLoop(recreatedWorld), Is.True);
        }

        private static TestResettingSystem CreateResettingSystemInPlayerLoop(World world)
        {
            var resettingSystem = world.CreateSystemManaged<TestResettingSystem>();
            world.GetOrCreateSystemManaged<SimulationSystemGroup>().AddSystemToUpdateList(resettingSystem);
            ScriptBehaviourUpdateOrder.AppendWorldToCurrentPlayerLoop(world);
            return resettingSystem;
        }
    }
}
