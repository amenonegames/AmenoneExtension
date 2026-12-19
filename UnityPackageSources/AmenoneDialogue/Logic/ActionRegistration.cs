using System;
using Cysharp.Threading.Tasks;
using LogicAbstract;

namespace Logic
{
    public class ActionRegistration : IActionRegistration
    {
        private readonly DialogueFunctionLibrary _functions;
        private readonly ICommandStorage _commandDispatcher;

        public ActionRegistration(DialogueFunctionLibrary functions, ICommandStorage commandDispatcher)
        {
            _functions = functions;
            _commandDispatcher = commandDispatcher;
        }

        // Command registration methods - CommandDispatcherに登録
        public void AddCommandHandler(string commandName, Action action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1>(string commandName, Action<T1> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1, T2>(string commandName, Action<T1, T2> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1, T2, T3>(string commandName, Action<T1, T2, T3> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1, T2, T3, T4>(string commandName, Action<T1, T2, T3, T4> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        // Async command registration methods - CommandDispatcherに登録
        public void AddCommandHandler(string commandName, Func<UniTask> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1>(string commandName, Func<T1, UniTask> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1, T2>(string commandName, Func<T1, T2, UniTask> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1, T2, T3>(string commandName, Func<T1, T2, T3, UniTask> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        public void AddCommandHandler<T1, T2, T3, T4>(string commandName, Func<T1, T2, T3, T4, UniTask> action)
        {
            _commandDispatcher.RegisterCommandHandler(commandName, action);
        }

        // Function registration methods
        public void AddFunction<TResult>(string functionName, Func<TResult> function)
        {
            _functions.Register(functionName, function);
        }

        public void AddFunction<T1, TResult>(string functionName, Func<T1, TResult> function)
        {
            _functions.Register(functionName, function);
        }

        public void AddFunction<T1, T2, TResult>(string functionName, Func<T1, T2, TResult> function)
        {
            _functions.Register(functionName, function);
        }

        public void AddFunction<T1, T2, T3, TResult>(string functionName, Func<T1, T2, T3, TResult> function)
        {
            _functions.Register(functionName, function);
        }

        public void AddFunction<T1, T2, T3, T4, TResult>(string functionName, Func<T1, T2, T3, T4, TResult> function)
        {
            _functions.Register(functionName, function);
        }

        // Remove handlers
        public void RemoveCommandHandler(string commandName)
        {
            _commandDispatcher.UnregisterCommandHandler(commandName);
        }

        public void RemoveFunction(string functionName)
        {
            _functions.Remove(functionName);
        }
    }
}
