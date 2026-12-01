using System;
using Unity.Entities;

namespace Amenone.EcsBridge
{
    // Play に入るたびに既定の World は作り直される。ドメインもシーンも再読み込みしない設定では、
    // 前の World で作った query を持ち続けてしまうので、使うたびに今の World のものか確かめて作り直す
    public sealed class DefaultWorldSingleton<T> where T : unmanaged, IComponentData
    {
        private readonly T _initialValue;
        private readonly bool _createsWhenMissing;
        private readonly DefaultWorldFollower _defaultWorld = new();
        private EntityQuery _query;

        public DefaultWorldSingleton(T initialValue = default, bool createsWhenMissing = true)
        {
            _initialValue = initialValue;
            _createsWhenMissing = createsWhenMissing;
        }

        public void Prepare() => FollowCurrentWorld();

        public bool Exists()
        {
            FollowCurrentWorld();
            return EntityCount() > 0;
        }

        public void Remove()
        {
            FollowCurrentWorld();
            var entityCount = EntityCount();
            if (entityCount == 0) return;

            SingletonComponent<T>.ThrowIfSeveral(entityCount);
            _defaultWorld.Current.EntityManager.DestroyEntity(_query.GetSingletonEntity());
        }

        public T Read()
        {
            FollowCurrentWorld();
            var entityCount = EntityCount();
            if (entityCount == 0)
            {
                throw new InvalidOperationException(
                    $"The default world has no {typeof(T).Name} singleton. Write it before reading it through Amenone.EcsBridge, or check Exists() first.");
            }

            SingletonComponent<T>.ThrowIfSeveral(entityCount);
            _defaultWorld.Current.EntityManager.CompleteDependencyBeforeRO<T>();
            return _query.GetSingleton<T>();
        }

        public void Write(T value)
        {
            FollowCurrentWorld();
            var entityCount = EntityCount();
            if (entityCount == 0)
            {
                _defaultWorld.Current.EntityManager.CreateSingleton(value);
                return;
            }

            SingletonComponent<T>.ThrowIfSeveral(entityCount);
            _defaultWorld.Current.EntityManager.CompleteDependencyBeforeRW<T>();
            _query.SetSingleton(value);
        }

        private int EntityCount() => _query.CalculateEntityCountWithoutFiltering();

        private void FollowCurrentWorld()
        {
            var world = DefaultWorldFollower.ExistingDefaultWorld();
            if (_defaultWorld.IsFollowing(world)) return;

            SingletonComponent<T>.ThrowIfEnableable();
            _query = world.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<T>());
            if (_createsWhenMissing && EntityCount() == 0) world.EntityManager.CreateSingleton(_initialValue);

            _defaultWorld.Follow(world);
        }
    }
}
