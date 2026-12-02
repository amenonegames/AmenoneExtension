using System;
using Unity.Entities;
using UnityEngine.LowLevel;

namespace Amenone.EcsBridge
{
    // Entity を消すだけでは、System が持つ状態と World の時刻の Entity が残るので、World ごと作り直す
    public sealed class DefaultWorldReset : IDefaultWorldReset
    {
        private const string DefaultWorldName = "Default World";

        public void Reset()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world is { IsCreated: true }) RemoveFromPlayerLoopAndDispose(world);

            DefaultWorldInitialization.Initialize(DefaultWorldName);
        }

        // 破棄した後の World の System は World を返さなくなり、PlayerLoop から外せないので、外してから破棄する。
        // 破棄が例外になったら、外す前の PlayerLoop に戻して、World が更新され続けるようにする
        private static void RemoveFromPlayerLoopAndDispose(World world)
        {
            var playerLoopBeforeRemoval = PlayerLoop.GetCurrentPlayerLoop();
            ScriptBehaviourUpdateOrder.RemoveWorldFromCurrentPlayerLoop(world);
            try
            {
                world.Dispose();
            }
            catch (ArgumentException exception)
            {
                PlayerLoop.SetPlayerLoop(playerLoopBeforeRemoval);
                throw new InvalidOperationException(
                    "DefaultWorldReset.Reset() can not dispose the default world while a system in the default world is updating (for example from a synchronous subscriber of a message that a system published). Call it outside the system update, for example from ITickable or IPostTickable.",
                    exception);
            }
            catch
            {
                PlayerLoop.SetPlayerLoop(playerLoopBeforeRemoval);
                throw;
            }
        }
    }
}
