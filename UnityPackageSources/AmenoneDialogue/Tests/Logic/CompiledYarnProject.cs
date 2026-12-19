using System.Collections.Generic;
using System.Linq;
using Google.Protobuf;
using UnityEngine;
using Yarn.Compiler;
using IType = Yarn.IType;
using Yarn.Unity;

namespace Logic.Tests
{
    internal static class CompiledYarnProject
    {
        public static YarnProject Create(string source, params Declaration[] functionDeclarations)
        {
            var project = ScriptableObject.CreateInstance<YarnProject>();
            project.compiledYarnProgram = Compile(source, functionDeclarations).Program.ToByteArray();
            return project;
        }

        public static Dictionary<string, string> LineTexts(string source, params Declaration[] functionDeclarations) =>
            Compile(source, functionDeclarations).StringTable.ToDictionary(entry => entry.Key, entry => entry.Value.text);

        public static Declaration Function(string functionName, IType returnType, params IType[] parameterTypes)
        {
            var type = new FunctionTypeBuilder().WithReturnType(returnType);
            foreach (var parameterType in parameterTypes) type.WithParameter(parameterType);
            return new DeclarationBuilder().WithName(functionName).WithType(type.FunctionType).Declaration;
        }

        private static CompilationResult Compile(string source, Declaration[] functionDeclarations) =>
            Yarn.Compiler.Compiler.Compile(CompilationJob.CreateFromString("test.yarn", source, functionDeclarations));
    }
}
