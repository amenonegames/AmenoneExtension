using NUnit.Framework;
using Unity.Entities;

namespace Amenone.EcsBridge.Tests
{
    public sealed class DefaultWorldSingletonBufferTest : DefaultWorldFixture
    {
        [Test]
        public void Buffer_WhenMissing_ShouldCreateEmptyBuffer()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestElement>();

            Assert.That(buffer.Buffer().Length, Is.Zero);
        }

        [Test]
        public void Prepare_WhenMissing_ShouldCreateEmptyBuffer()
        {
            new DefaultWorldSingletonBuffer<TestElement>().Prepare();

            Assert.That(EntityCountOf<TestElement>(DefaultWorld), Is.EqualTo(1));
            Assert.That(DefaultWorld.EntityManager.CreateEntityQuery(typeof(TestElement)).GetSingletonBuffer<TestElement>().Length, Is.Zero);
        }

        [Test]
        public void Buffer_AfterAdd_ShouldKeepElements()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestElement>();

            buffer.Buffer().Add(new TestElement { Value = 3 });

            Assert.That(buffer.Buffer().Length, Is.EqualTo(1));
            Assert.That(buffer.Buffer()[0].Value, Is.EqualTo(3));
        }

        [Test]
        public void Buffer_AfterDefaultWorldReplaced_ShouldUseBufferOfNewWorld()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestElement>();
            buffer.Buffer().Add(new TestElement { Value = 3 });

            ReplaceDefaultWorld();

            Assert.That(buffer.Buffer().Length, Is.Zero);
        }

        [Test]
        public void Buffer_AfterEntityDestroyedInSameWorld_ShouldCreateEmptyBufferAgain()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestElement>();
            buffer.Buffer().Add(new TestElement { Value = 3 });

            DefaultWorld.EntityManager.DestroyEntity(DefaultWorld.EntityManager.CreateEntityQuery(typeof(TestElement)));

            Assert.That(buffer.Buffer().Length, Is.Zero);
            Assert.That(EntityCountOf<TestElement>(DefaultWorld), Is.EqualTo(1));
        }

        [Test]
        public void Buffer_WhenSeveralEntitiesHaveElement_ShouldThrowSeveralEntities()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestElement>();
            buffer.Prepare();
            DefaultWorld.EntityManager.CreateEntity(ComponentType.ReadWrite<TestElement>());

            Assert.That(() => buffer.Buffer(), Throws.InvalidOperationException.With.Message.Contains("2 entities with TestElement"));
        }

        [Test]
        public void Buffer_WhenElementIsEnableable_ShouldThrowEnableableNotSupported()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestEnableableElement>();

            Assert.That(() => buffer.Buffer(), Throws.InvalidOperationException.With.Message.Contains("is an enableable component"));
        }

        [Test]
        public void Buffer_AfterFailingToFollowNewWorld_ShouldFollowNewWorldOnRetry()
        {
            var buffer = new DefaultWorldSingletonBuffer<TestElement>();
            buffer.Buffer().Add(new TestElement { Value = 3 });
            var nextWorld = ReplaceDefaultWorld();

            nextWorld.EntityManager.BeginExclusiveEntityTransaction();
            Assert.That(() => buffer.Buffer(), Throws.InvalidOperationException);
            nextWorld.EntityManager.EndExclusiveEntityTransaction();

            Assert.That(buffer.Buffer().Length, Is.Zero);
            Assert.That(EntityCountOf<TestElement>(nextWorld), Is.EqualTo(1));
        }
    }
}
