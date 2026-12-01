using System;
using Microsoft.CodeAnalysis;

namespace Amenone.AutoComponentProperty
{
    [Flags]
    internal enum GetFrom
    {
        This = 1,
        Children = 1 << 1,
        Parent = 1 << 2,
    }

    internal static class ComponentLookup
    {
        public static GetFrom Requested(AttributeData attribute)
        {
            var requested = attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int positional
                ? positional
                : (int)GetFrom.This;
            foreach (var named in attribute.NamedArguments)
            {
                if (named.Key == "from" && named.Value.Value is int value)
                {
                    requested = value;
                }
            }

            return (GetFrom)requested;
        }

        public static GetFrom? Resolve(GetFrom requested, bool isArray) =>
            requested is GetFrom.This or GetFrom.Children or GetFrom.Parent ? requested
            : isArray ? null
            : GetFrom.This;

        // A cast rather than 'this.': a method the user's type or its base classes declare with 'new', or an overload
        // they add, would otherwise be called instead of Unity's.
        private const string UnityComponentReceiver = "((global::UnityEngine.Component)this)";

        public static string Call(GetFrom from, bool isArray, string componentType) =>
            $"{UnityComponentReceiver}.{MethodCall(from, isArray, componentType)}";

        private static string MethodCall(GetFrom from, bool isArray, string componentType) =>
            (from, isArray) switch
            {
                (GetFrom.Children, false) => $"GetComponentInChildren<{componentType}>(true)",
                (GetFrom.Children, true) => $"GetComponentsInChildren<{componentType}>(true)",
                (GetFrom.Parent, false) => $"GetComponentInParent<{componentType}>(true)",
                (GetFrom.Parent, true) => $"GetComponentsInParent<{componentType}>(true)",
                (_, true) => $"GetComponents<{componentType}>()",
                _ => $"GetComponent<{componentType}>()",
            };
    }
}
