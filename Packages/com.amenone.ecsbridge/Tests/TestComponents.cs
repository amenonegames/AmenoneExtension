using Unity.Entities;

namespace Amenone.EcsBridge.Tests
{
    public struct TestValue : IComponentData
    {
        public int Value;
    }

    public struct TestElement : IBufferElementData
    {
        public int Value;
    }

    public struct TestEnableableValue : IComponentData, IEnableableComponent
    {
        public int Value;
    }

    public struct TestEnableableElement : IBufferElementData, IEnableableComponent
    {
        public int Value;
    }
}
