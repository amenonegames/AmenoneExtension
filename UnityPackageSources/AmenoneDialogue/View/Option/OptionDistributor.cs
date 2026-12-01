using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using ViewAbstract;

namespace View.Option
{
    public class OptionDistributor: IOptionDistributable
    {
        private readonly ImmutableArray<IOptionRoot> _optionRoots;
        private readonly IOptionViewFactory _optionViewFactory;
        private readonly List<IOptionView> _activatedOptions = new();

        public OptionDistributor(IReadOnlyList<IOptionRoot> OptionRoots, IOptionViewFactory OptionViewFactory)
        {
            _optionRoots = OptionRoots.ToImmutableArray();
            _optionViewFactory = OptionViewFactory;
        }

        public async UniTask DistributeOptionAsync(OptionViewContext context, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return;

            var createdViews = new List<IOptionView>();
            var activations = context.Options.Select(optionData => ActivateInRoot(optionData, createdViews)).ToArray();
            await UniTask.WhenAll(activations);

            if (cancellationToken.IsCancellationRequested) await ClearAsync(createdViews);
        }

        public UniTask ClearOptionsAsync(int selectedIndex, CancellationToken cancellationToken) => ClearAsync(_activatedOptions.ToArray());

        private UniTask ActivateInRoot(OptionViewData optionData, List<IOptionView> createdViews)
        {
            var root = FindRoot(optionData.MetaData.Key) ?? FindRoot(OptionViewKey.Default);
            if (root == null)
            {
                Debug.LogWarning($"No OptionRoot with key '{optionData.MetaData.Key}' or '{OptionViewKey.Default}'. Option {optionData.index} is not shown.");
                return UniTask.CompletedTask;
            }

            var optionView = _optionViewFactory.Create();
            createdViews.Add(optionView);
            _activatedOptions.Add(optionView);
            optionView.OptionViewTransform.SetParent(root.Transform);
            optionView.OptionViewTransform.localPosition = Vector3.zero;
            return optionView.Activate(optionData);
        }

        private IOptionRoot FindRoot(OptionViewKey key) => _optionRoots.FirstOrDefault(x => x.Key == key);

        private UniTask ClearAsync(IReadOnlyCollection<IOptionView> views)
        {
            foreach (var view in views) _activatedOptions.Remove(view);
            return UniTask.WhenAll(views.Select(view => view.Clear()));
        }
    }
}