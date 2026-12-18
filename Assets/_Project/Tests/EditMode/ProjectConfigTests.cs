using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using WhereAreU.Core.Common;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Verifies that Unity project configuration matches <see cref="Layers"/>, <see cref="SortingLayers"/>,
    /// and <see cref="SceneNames.BuildOrder"/>.
    /// </summary>
    public sealed class ProjectConfigTests
    {
        [Test]
        public void LayersConstants_MatchConfiguredLayerIndices()
        {
            Assert.That(LayerMask.NameToLayer(Layers.PlayerName), Is.EqualTo(Layers.Player));
            Assert.That(LayerMask.NameToLayer(Layers.WorldName), Is.EqualTo(Layers.World));
            Assert.That(LayerMask.NameToLayer(Layers.InteractableName), Is.EqualTo(Layers.Interactable));
            Assert.That(LayerMask.NameToLayer(Layers.TriggerName), Is.EqualTo(Layers.Trigger));
            Assert.That(LayerMask.NameToLayer(Layers.EnemyName), Is.EqualTo(Layers.Enemy));
        }

        [Test]
        public void SortingLayers_MatchExpectedOrder()
        {
            var configured = SortingLayer.layers.Select(layer => layer.name).ToArray();
            Assert.That(configured, Is.EqualTo(SortingLayers.Ordered));
        }

        [Test]
        public void BuildSettings_MatchSceneNamesBuildOrder()
        {
            var configuredScenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => Path.GetFileNameWithoutExtension(scene.path))
                .ToArray();

            Assert.That(configuredScenes, Is.EqualTo(SceneNames.BuildOrder));
        }
    }
}
