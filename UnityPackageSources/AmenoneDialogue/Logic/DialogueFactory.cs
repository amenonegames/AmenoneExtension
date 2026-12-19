using LogicAbstract;
using Yarn;
using Yarn.Unity;

namespace Logic
{
    public class DialogueFactory : IDialogueFactory
    {
        private readonly IVariableStorage _variableStorage;
        private readonly YarnProject _yarnProject;

        public DialogueFactory(IVariableStorage variableStorage, YarnProject yarnProject)
        {
            _variableStorage = variableStorage;
            _yarnProject = yarnProject;
        }

        public Dialogue Create() => new(_variableStorage) { Program = _yarnProject.Program };
    }
}
