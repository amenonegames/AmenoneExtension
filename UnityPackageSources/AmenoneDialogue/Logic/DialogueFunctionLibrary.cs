using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Logic
{
    public sealed class DialogueFunctionLibrary
    {
        private readonly Dictionary<string, Delegate> _functions = new();

        public void Register(string functionName, Delegate function) => _functions[functionName] = function;

        public void Remove(string functionName) => _functions.Remove(functionName);

        public bool Contains(string functionName) => _functions.ContainsKey(functionName);

        public IConvertible Invoke(string functionName, IConvertible[] parameters)
        {
            var function = _functions[functionName];
            var result = InvokeUnwrapped(function, ConvertArguments(functionName, function, parameters));
            if (result is IConvertible convertible) return convertible;
            throw new InvalidOperationException($"The function '{functionName}' returned {result?.GetType().Name ?? "null"}, which is not IConvertible.");
        }

        private static object InvokeUnwrapped(Delegate function, object[] arguments)
        {
            try
            {
                return function.DynamicInvoke(arguments);
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }

        private static object[] ConvertArguments(string functionName, Delegate function, IConvertible[] parameters)
        {
            var parameterTypes = function.GetType().GetMethod("Invoke").GetParameters().Select(parameter => parameter.ParameterType).ToArray();
            if (parameterTypes.Length != parameters.Length)
            {
                throw new ArgumentException($"The function '{functionName}' expects {parameterTypes.Length} arguments, but the script passed {parameters.Length}.");
            }

            return parameters.Select((parameter, index) => ConvertArgument(functionName, parameter, parameterTypes[index], index)).ToArray();
        }

        private static object ConvertArgument(string functionName, IConvertible parameter, Type parameterType, int index)
        {
            try
            {
                return Convert.ChangeType(parameter, parameterType, CultureInfo.InvariantCulture);
            }
            catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException)
            {
                throw new ArgumentException($"The function '{functionName}' cannot take argument {index} as {parameterType.Name}.", exception);
            }
        }
    }
}
