using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using View.Option;
using ViewAbstract;
using Object = UnityEngine.Object;

namespace View.Tests
{
    public sealed class OptionDistributorTest
    {
        private const int NoSelectedOptionIndex = -1;

        private List<GameObject> _createdObjects;
        private RecordingOptionViewFactory _viewFactory;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<GameObject>();
            _viewFactory = new RecordingOptionViewFactory(CreateGameObject);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var createdObject in _createdObjects) Object.DestroyImmediate(createdObject);
        }

        [Test]
        public void DistributeOptionAsync_NoRootForTheTag_ShouldPlaceTheOptionUnderTheDefaultRoot()
        {
            var defaultRoot = CreateRoot(OptionViewKey.Default);
            var distributor = CreateDistributor(CreateRoot(OptionViewKey.Center), defaultRoot);

            Distribute(distributor, OptionWithKey(OptionViewKey.Left), CancellationToken.None);

            Assert.That(_viewFactory.CreatedViews.Count, Is.EqualTo(1));
            Assert.That(_viewFactory.CreatedViews[0].OptionViewTransform.parent, Is.EqualTo(defaultRoot.Transform));
        }

        [Test]
        public void DistributeOptionAsync_NoRootForTheTagOrDefault_ShouldWarnAndNotCreateTheView()
        {
            var distributor = CreateDistributor(CreateRoot(OptionViewKey.Left));
            LogAssert.Expect(LogType.Warning, new Regex("No OptionRoot with key 'Center' or 'Default'"));

            Distribute(distributor, OptionWithKey(OptionViewKey.Center), CancellationToken.None);

            Assert.That(_viewFactory.CreatedViews, Is.Empty);
        }

        [Test]
        public void DistributeOptionAsync_TokenAlreadyCanceled_ShouldNotCreateTheView()
        {
            var distributor = CreateDistributor(CreateRoot(OptionViewKey.Default));

            Distribute(distributor, OptionWithKey(OptionViewKey.Default), new CancellationToken(true));

            Assert.That(_viewFactory.CreatedViews, Is.Empty);
        }

        [Test]
        public void DistributeOptionAsync_CanceledWhileActivating_ShouldClearTheActivatedView()
        {
            var distributor = CreateDistributor(CreateRoot(OptionViewKey.Default));
            var activationFinish = new UniTaskCompletionSource();
            _viewFactory.Activation = activationFinish.Task;
            using var cancellation = new CancellationTokenSource();
            var distributing = distributor.DistributeOptionAsync(ContextOf(OptionWithKey(OptionViewKey.Default)), cancellation.Token);

            cancellation.Cancel();
            activationFinish.TrySetResult();
            distributing.GetAwaiter().GetResult();

            Assert.That(_viewFactory.CreatedViews.Count, Is.EqualTo(1));
            Assert.That(_viewFactory.CreatedViews[0].ClearCount, Is.EqualTo(1));
        }

        [Test]
        public void DistributeOptionAsync_ClearedByStopBeforeActivationFinishes_ShouldClearTheViewAgainAfterActivation()
        {
            var distributor = CreateDistributor(CreateRoot(OptionViewKey.Default));
            var activationFinish = new UniTaskCompletionSource();
            _viewFactory.Activation = activationFinish.Task;
            using var cancellation = new CancellationTokenSource();
            var distributing = distributor.DistributeOptionAsync(ContextOf(OptionWithKey(OptionViewKey.Default)), cancellation.Token);

            cancellation.Cancel();
            distributor.ClearOptionsAsync(NoSelectedOptionIndex, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(_viewFactory.CreatedViews[0].ClearCount, Is.EqualTo(1));
            activationFinish.TrySetResult();
            distributing.GetAwaiter().GetResult();

            Assert.That(_viewFactory.CreatedViews[0].ClearCount, Is.EqualTo(2));
        }

        [Test]
        public void DistributeOptionAsync_CanceledAfterTheNextCallShowedItsOptions_ShouldLeaveTheNextOptions()
        {
            var distributor = CreateDistributor(CreateRoot(OptionViewKey.Default));
            var staleActivationFinish = new UniTaskCompletionSource();
            _viewFactory.Activation = staleActivationFinish.Task;
            using var cancellation = new CancellationTokenSource();
            var staleDistributing = distributor.DistributeOptionAsync(ContextOf(OptionWithKey(OptionViewKey.Default)), cancellation.Token);
            cancellation.Cancel();
            _viewFactory.Activation = UniTask.CompletedTask;
            Distribute(distributor, OptionWithKey(OptionViewKey.Default), CancellationToken.None);
            var staleView = _viewFactory.CreatedViews[0];
            var nextView = _viewFactory.CreatedViews[1];

            staleActivationFinish.TrySetResult();
            staleDistributing.GetAwaiter().GetResult();
            Assert.That(staleView.ClearCount, Is.EqualTo(1));
            Assert.That(nextView.ClearCount, Is.Zero);
            distributor.ClearOptionsAsync(NoSelectedOptionIndex, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(staleView.ClearCount, Is.EqualTo(1));
            Assert.That(nextView.ClearCount, Is.EqualTo(1));
        }

        private static OptionViewData OptionWithKey(OptionViewKey key) =>
            new(0, default, new OptionViewMetaData(key, Array.Empty<OptionViewTag>()));

        private static OptionViewContext ContextOf(OptionViewData option) => new(new[] { option });

        private static void Distribute(OptionDistributor distributor, OptionViewData option, CancellationToken token) =>
            distributor.DistributeOptionAsync(ContextOf(option), token).GetAwaiter().GetResult();

        private OptionDistributor CreateDistributor(params IOptionRoot[] roots) => new(roots, _viewFactory);

        private IOptionRoot CreateRoot(OptionViewKey key) => new FixedKeyOptionRoot(key, CreateGameObject().transform);

        private GameObject CreateGameObject()
        {
            var createdObject = new GameObject();
            _createdObjects.Add(createdObject);
            return createdObject;
        }

        private sealed class FixedKeyOptionRoot : IOptionRoot
        {
            public FixedKeyOptionRoot(OptionViewKey key, Transform transform)
            {
                Key = key;
                Transform = transform;
            }

            public OptionViewKey Key { get; }

            public Transform Transform { get; }
        }

        private sealed class RecordingOptionViewFactory : IOptionViewFactory
        {
            private readonly Func<GameObject> _createGameObject;

            public RecordingOptionViewFactory(Func<GameObject> createGameObject) => _createGameObject = createGameObject;

            public List<RecordingOptionView> CreatedViews { get; } = new();

            public UniTask Activation { get; set; } = UniTask.CompletedTask;

            public IOptionView Create()
            {
                var view = new RecordingOptionView(_createGameObject().transform, Activation);
                CreatedViews.Add(view);
                return view;
            }
        }

        private sealed class RecordingOptionView : IOptionView
        {
            private readonly UniTask _activation;

            public RecordingOptionView(Transform transform, UniTask activation)
            {
                OptionViewTransform = transform;
                _activation = activation;
            }

            public Transform OptionViewTransform { get; }

            public int ClearCount { get; private set; }

            public UniTask Activate(OptionViewData data) => _activation;

            public UniTask Focus() => UniTask.CompletedTask;

            public UniTask UnFocus() => UniTask.CompletedTask;

            public UniTask Select() => UniTask.CompletedTask;

            public UniTask Clear()
            {
                ClearCount++;
                return UniTask.CompletedTask;
            }
        }
    }
}
