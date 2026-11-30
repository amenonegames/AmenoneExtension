using System;
using System.Collections.Immutable;
using System.Linq;

namespace Amenone.AutoComponentProperty
{
    internal static class TypeOutputs
    {
        // Ordered by hint name: the per-type outputs are compared by position with the previous run.
        public static ImmutableArray<TypeOutput> Group(ImmutableArray<FieldRead?> reads) =>
            reads
                .Where(read => read != null)
                .Select(read => read!)
                .GroupBy(read => read.HintName, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(ToOutput)
                .ToImmutableArray();

        private static TypeOutput ToOutput(IGrouping<string, FieldRead> fields)
        {
            var diagnostics = fields.SelectMany(field => field.Diagnostics).Distinct().ToEquatableArray();
            if (fields.Any(field => field.Shell is null))
            {
                return new TypeOutput(fields.Key, null, EquatableArray<PropertySpec>.Empty, diagnostics);
            }

            var properties = fields
                .Select(field => field.Property)
                .Where(property => property != null)
                .Select(property => property!)
                .ToEquatableArray();
            return new TypeOutput(fields.Key, fields.First().Shell, properties, diagnostics);
        }
    }
}
