using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace Amenone.EcsBridge.Tests
{
    [DisableAutoCreation]
    public partial class TestValueWriteJobSystem : SystemBase
    {
        private ComponentLookup<TestValue> _values;
        private EntityQuery _query;

        public int ValueToWrite { get; set; }

        protected override void OnCreate()
        {
            _values = GetComponentLookup<TestValue>();
            _query = GetEntityQuery(ComponentType.ReadWrite<TestValue>());
        }

        protected override void OnUpdate()
        {
            _values.Update(this);
            var job = new WriteJob { Values = _values, Target = _query.GetSingletonEntity(), Value = ValueToWrite };
            Dependency = job.Schedule(Dependency);
        }

        private struct WriteJob : IJob
        {
            public ComponentLookup<TestValue> Values;
            public Entity Target;
            public int Value;

            public void Execute() => Values[Target] = new TestValue { Value = Value };
        }
    }

    [DisableAutoCreation]
    public partial class TestValueReadJobSystem : SystemBase
    {
        private ComponentLookup<TestValue> _values;
        private EntityQuery _query;
        private NativeArray<int> _readValue;

        public int ReadValue => _readValue[0];

        protected override void OnCreate()
        {
            _values = GetComponentLookup<TestValue>(true);
            _query = GetEntityQuery(ComponentType.ReadOnly<TestValue>());
            _readValue = new NativeArray<int>(1, Allocator.Persistent);
        }

        protected override void OnDestroy() => _readValue.Dispose();

        protected override void OnUpdate()
        {
            _values.Update(this);
            var job = new ReadJob { Values = _values, Target = _query.GetSingletonEntity(), ReadValue = _readValue };
            Dependency = job.Schedule(Dependency);
        }

        private struct ReadJob : IJob
        {
            [ReadOnly] public ComponentLookup<TestValue> Values;
            public Entity Target;
            public NativeArray<int> ReadValue;

            public void Execute() => ReadValue[0] = Values[Target].Value;
        }
    }
}
