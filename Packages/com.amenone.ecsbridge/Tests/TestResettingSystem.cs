using System;
using Unity.Entities;

namespace Amenone.EcsBridge.Tests
{
    [DisableAutoCreation]
    public partial class TestResettingSystem : SystemBase
    {
        public Exception ResetException { get; private set; }

        protected override void OnUpdate()
        {
            try
            {
                new DefaultWorldReset().Reset();
            }
            catch (Exception exception)
            {
                ResetException = exception;
            }
        }
    }
}
