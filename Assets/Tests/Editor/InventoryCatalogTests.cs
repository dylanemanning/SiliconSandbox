using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class InventoryCatalogTests
{
    InventoryCatalog Catalog => AssetDatabase.LoadAssetAtPath<InventoryCatalog>(InventoryBlockImageBuilder.CatalogPath);

    [Test]
    public void CatalogContainsEveryComponentTypeAndThePackagingWand()
    {
        Assert.That(Catalog,Is.Not.Null);
        Assert.That(Catalog.Items.Count,Is.EqualTo(15));
        Assert.That(Catalog.Items.Select(i=>i.Id).Distinct().Count(),Is.EqualTo(15));
        Assert.That(Catalog.Items.Select(i=>i.Icon).Distinct().Count(),Is.EqualTo(15));
        foreach(var item in Catalog.Items)
        {
            Assert.That(item.DisplayName,Is.Not.Empty);
            Assert.That(item.Icon,Is.Not.Null,item.Id);
            if (item.ItemType == InventoryItemType.PackagingWand)
            {
                Assert.That(item.Id,Is.EqualTo("packaging_wand"));
                Assert.That(item.Prefab,Is.Null);
            }
            else
            {
                Assert.That(item.Prefab,Is.Not.Null,item.Id);
                Assert.That(PrefabUtility.IsPartOfPrefabAsset(item.Prefab),Is.True,item.Id);
            }
        }
        var blocks = Catalog.Items.Where(i=>i.ItemType==InventoryItemType.Block).ToArray();
        var gates=blocks.Select(i=>i.Prefab.GetComponent<GateBlock>()).Where(g=>g!=null).ToArray();
        Assert.That(gates.Select(g=>g.GateType).Distinct().Count(),Is.EqualTo(8));
        Assert.That(blocks.Count(i=>i.Prefab.GetComponent<LogicWireBlock>()!=null),Is.EqualTo(1));
        Assert.That(blocks.Count(i=>i.Prefab.GetComponent<LogicClockSource>()!=null),Is.EqualTo(1));
        Assert.That(blocks.Count(i=>i.Prefab.GetComponent<StateViewerBlock>()!=null),Is.EqualTo(1));
        Assert.That(blocks.Count(i=>i.Prefab.name=="Block"),Is.EqualTo(1));
        Assert.That(Catalog.Items.Count(i=>i.Id=="constant_signal"),Is.EqualTo(1));
        var label = Catalog.Items.Single(i=>i.Id=="signal_label");
        Assert.That(label.DisplayName,Is.EqualTo("Signal Label"));
        // The catalog must reference the label's own component, and the prefab must
        // carry only one Block, or every label would be saved twice.
        Assert.That(label.Prefab,Is.InstanceOf<SignalLabelBlock>());
        Assert.That(label.Prefab.GetComponents<Block>().Length,Is.EqualTo(1));
        Assert.That(label.Prefab.occupiesGrid,Is.False);
    }

    [Test]
    public void GeneratedSpritesHaveVisibleModelsTransparentMarginsAndNoErrorShaderPixels()
    {
        foreach(var item in Catalog.Items)
        {
            if (item.ItemType == InventoryItemType.PackagingWand) continue;

            string path=AssetDatabase.GetAssetPath(item.Icon);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.textureType,Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.alphaIsTransparency,Is.True);
            Assert.That(importer.mipmapEnabled,Is.False);
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                Assert.That(image.LoadImage(File.ReadAllBytes(path)),Is.True);
                Assert.That(image.width,Is.EqualTo(256));Assert.That(image.height,Is.EqualTo(256));
                var pixels=image.GetPixels32();
                Assert.That(pixels.Count(p=>p.a==0),Is.GreaterThan(1000),item.Id);
                Assert.That(pixels.Count(p=>p.a>200),Is.GreaterThan(1000),item.Id);
                Assert.That(pixels.Count(p=>p.a>200 && p.r>240 && p.g<10 && p.b>240),Is.Zero,item.Id);
                Assert.That(pixels[0].a,Is.Zero,item.Id);
                if(item.Prefab.GetComponent<GateBlock>()!=null)
                    Assert.That(pixels.Count(p=>p.a>200 && p.r>180 && p.g>180 && p.b>180),Is.GreaterThan(5),item.Id+" white symbol");
            }
            finally { Object.DestroyImmediate(image); }
        }
    }

    [Test]
    public void PackagingWandHasItsOwnVisibleIconWithoutAPlaceablePrefab()
    {
        var wand = Catalog.Items.Single(item => item.ItemType == InventoryItemType.PackagingWand);

        Assert.That(wand.Prefab, Is.Null);
        Assert.That(wand.DisplayName, Is.EqualTo("Packaging wand"));
        Assert.That(wand.Icon, Is.Not.Null);
        Assert.That(wand.Icon.texture.width, Is.EqualTo(256));
        Assert.That(wand.Icon.texture.height, Is.EqualTo(256));
    }

    [Test]
    public void SlotCanReplaceAndClearItsEntryWithoutChangingLayout()
    {
        var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(InventoryGridBuilder.PrefabPath));
        try
        {
            var slot=root.GetComponentsInChildren<InventorySlotImage>(true)[0];
            var rect=slot.GetComponent<RectTransform>();var original=rect.sizeDelta;
            slot.SetItem(Catalog.Items[11]);
            Assert.That(slot.Sprite,Is.EqualTo(Catalog.Items[11].Icon));
            Assert.That(slot.Item.Prefab,Is.EqualTo(Catalog.Items[11].Prefab));
            Assert.That(slot.Image.enabled,Is.True);Assert.That(slot.Image.preserveAspect,Is.True);
            slot.SetItem(null);
            Assert.That(slot.Sprite,Is.Null);Assert.That(slot.Item,Is.Null);
            Assert.That(slot.Image.enabled,Is.False);Assert.That(slot.ComponentName,Is.Empty);
            Assert.That(rect.sizeDelta,Is.EqualTo(original));
        }
        finally { Object.DestroyImmediate(root); }
    }
}
