using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker.Tests
{
    /// <summary>
    /// Unity EditMode integration tests for the real AssetDatabase, Material,
    /// SerializedObject and Undo paths. These tests require Unity 2022.3 and
    /// EAGLE is not needed (the catalog gateway is faked).
    /// </summary>
    public sealed class PickerIntegrationTests
    {
        public sealed class PickerTestAsset : ScriptableObject
        {
            public Texture2D texture;
        }

        private sealed class PagingGateway : IEagleGateway
        {
            public EagleItem[] items = new EagleItem[0];
            public string libraryName = "Test Library";
            public string libraryPath = "T:/EagleStub";
            public bool switchOnSecondLibraryCall;
            private int _libraryCalls;

            public Task<EagleLibraryData> GetLibraryAsync(CancellationToken cancellationToken)
            {
                _libraryCalls++;
                string path = libraryPath;
                string name = libraryName;
                if (switchOnSecondLibraryCall && _libraryCalls >= 2)
                {
                    path = libraryPath + "-switched";
                    name = libraryName + " switched";
                }
                return Task.FromResult(new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor { path = path, name = name },
                    folders = new EagleFolder[0]
                });
            }

            public Task<EagleItemPage> GetItemsPageAsync(
                int limit, int offset, CancellationToken cancellationToken)
            {
                var page = new List<EagleItem>();
                for (int i = offset; i < items.Length && i < offset + limit; i++)
                    page.Add(items[i]);
                return Task.FromResult(new EagleItemPage
                {
                    items = page.ToArray(), limit = limit, offset = offset
                });
            }

            public Task<string> GetItemFilePathAsync(string itemId, CancellationToken cancellationToken)
            {
                return Task.FromResult<string>(null);
            }

            public Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken)
            {
                return Task.FromResult<EagleItem>(null);
            }

            public Task<EagleItem> UpdateItemTagsAsync(
                string itemId, string[] tags, CancellationToken cancellationToken)
            {
                return Task.FromResult<EagleItem>(null);
            }
        }

        private static Material CreateTestMaterial(out Texture2D oldTexture)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("UI/Default");
            Assert.IsNotNull(shader, "No usable built-in shader in this project.");
            var material = new Material(shader) { name = "EAGLE Integration Test Material" };
            Assert.IsTrue(material.HasProperty("_MainTex"), "The test shader has no _MainTex property.");
            oldTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Old Texture" };
            material.SetTexture("_MainTex", oldTexture);
            return material;
        }

        [Test]
        public void CatalogService_PagesUntilEmpty_AndRejectsLibrarySwitch()
        {
            var gateway = new PagingGateway();
            var many = new List<EagleItem>();
            for (int i = 0; i < CatalogService.PageSize + 3; i++)
                many.Add(new EagleItem { id = "id-" + i, name = "Item " + i, ext = "png" });
            gateway.items = many.ToArray();
            var service = new CatalogService(gateway);
            CatalogLoadResult result = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsNotNull(result.snapshot);
            Assert.AreEqual(CatalogService.PageSize + 3, result.snapshot.TotalCount);
            // CatalogService deliberately keeps paging until an empty page so a
            // short page can never be mistaken for the end of the catalog.
            Assert.AreEqual(3, result.pageCount);

            var switched = new PagingGateway
            {
                items = new[] { new EagleItem { id = "x", name = "X", ext = "png" } },
                switchOnSecondLibraryCall = true
            };
            bool rejected = false;
            try
            {
                new CatalogService(switched).LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (EagleApiException)
            {
                rejected = true;
            }
            Assert.IsTrue(rejected, "A library switch during reading must reject the snapshot.");
        }

        [Test]
        public void UnityTargetAdapter_MaterialApply_Readback_AndUndo()
        {
            Material material = CreateTestMaterial(out Texture2D oldTexture);
            var replacement = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Replacement" };
            try
            {
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material }, "_MainTex", "test material");
                TargetApplyOutcome applied = UnityTargetAdapter.Apply(
                    binding.snapshot, binding.objects, replacement);
                Assert.IsTrue(applied.success, applied.error);
                Assert.AreEqual(1, applied.appliedCount);
                Assert.AreSame(replacement, material.GetTexture("_MainTex"));

                Undo.PerformUndo();
                Assert.AreSame(oldTexture, material.GetTexture("_MainTex"),
                    "Unity Undo should restore the previous material texture reference.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(replacement);
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(oldTexture);
            }
        }

        [Test]
        public void UnityTargetAdapter_PreflightFailure_WritesNoPartialTargets()
        {
            Material material = CreateTestMaterial(out Texture2D oldTexture);
            var replacement = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Replacement" };
            try
            {
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material, null }, "_MainTex", "two materials");
                TargetApplyOutcome applied = UnityTargetAdapter.Apply(
                    binding.snapshot, binding.objects, replacement);
                Assert.IsFalse(applied.success);
                Assert.AreEqual(0, applied.appliedCount);
                Assert.AreSame(oldTexture, material.GetTexture("_MainTex"),
                    "Preflight must prevent a partial write to the valid material.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(replacement);
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(oldTexture);
            }
        }

        [Test]
        public void UnityTargetAdapter_SerializedProperty_ApplyAndUndo()
        {
            PickerTestAsset asset = ScriptableObject.CreateInstance<PickerTestAsset>();
            var oldTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Old" };
            var replacement = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "New" };
            asset.texture = oldTexture;
            try
            {
                UnityTargetBinding binding = UnityTargetAdapter.CreateSerializedBinding(
                    new UnityEngine.Object[] { asset }, "texture", "asset.texture");
                TargetApplyOutcome applied = UnityTargetAdapter.Apply(
                    binding.snapshot, binding.objects, replacement);
                Assert.IsTrue(applied.success, applied.error);
                Assert.AreSame(replacement, asset.texture);

                Undo.PerformUndo();
                Assert.AreSame(oldTexture, asset.texture,
                    "Unity Undo should restore the previous serialized texture reference.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(replacement);
                UnityEngine.Object.DestroyImmediate(oldTexture);
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
