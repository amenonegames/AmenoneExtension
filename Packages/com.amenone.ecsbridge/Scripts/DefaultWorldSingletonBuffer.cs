using Unity.Entities;

namespace Amenone.EcsBridge
{
    // DefaultWorldSingleton と同じく、World が作り直されたら query とバッファを作り直す
    public sealed class DefaultWorldSingletonBuffer<T> where T : unmanaged, IBufferElementData
    {
        private readonly DefaultWorldFollower _defaultWorld = new();
        private EntityQuery _query;

        public void Prepare() => FollowCurrentWorld();

        public DynamicBuffer<T> Buffer()
        {
            FollowCurrentWorld();
            var entityCount = EntityCount();
            if (entityCount == 0) _defaultWorld.Current.EntityManager.CreateSingletonBuffer<T>();

            SingletonComponent<T>.ThrowIfSeveral(entityCount);
            return _query.GetSingletonBuffer<T>();
        }

        private int EntityCount() => _query.CalculateEntityCountWithoutFiltering();

        private void FollowCurrentWorld()
        {
            var world = DefaultWorldFollower.ExistingDefaultWorld();
            if (_defaultWorld.IsFollowing(world)) return;

            SingletonComponent<T>.ThrowIfEnableable();
            _query = world.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<T>());
            if (EntityCount() == 0) world.EntityManager.CreateSingletonBuffer<T>();

            _defaultWorld.Follow(world);
        }
    }
}
