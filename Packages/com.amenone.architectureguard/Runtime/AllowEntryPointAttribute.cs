using System;

namespace Amenone.ArchitectureGuard
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
    public sealed class AllowEntryPointAttribute : Attribute
    {
        public AllowEntryPointAttribute(string reason) => Reason = reason;

        public string Reason { get; }
    }
}
