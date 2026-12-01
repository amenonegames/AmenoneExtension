using System;
using Unity.Entities;

namespace Amenone.EcsBridge
{
    // Entities の安全チェックの有無によらず、どのビルドでも同じ例外にするため、件数と enableable かどうかを自分で確かめる
    internal static class SingletonComponent<T> where T : unmanaged
    {
        public static void ThrowIfEnableable()
        {
            if (!TypeManager.IsEnableable(TypeManager.GetTypeIndex<T>())) return;

            throw new InvalidOperationException(
                $"{typeof(T).Name} is an enableable component. Singletons through Amenone.EcsBridge do not support enableable components.");
        }

        public static void ThrowIfSeveral(int entityCount)
        {
            if (entityCount <= 1) return;

            throw new InvalidOperationException(
                $"The default world has {entityCount} entities with {typeof(T).Name}, but a singleton through Amenone.EcsBridge expects at most one.");
        }
    }
}
