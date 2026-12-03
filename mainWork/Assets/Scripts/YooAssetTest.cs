using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;
using YooAsset;

public class YooAssetTest : MonoBehaviour
{
    private ResourcePackage _package;
    public Image temp;
    private IEnumerator Start()
    {
        yield return InitYooAsset();

        var handle = _package.LoadAssetAsync<SpriteAtlas>("Atlas_Btns_old");
        yield return handle;
        var atlas = handle.AssetObject as SpriteAtlas;
        Sprite sprite = atlas.GetSprite("img_common_bg_erji_syq_1");
        temp.sprite = sprite;
    }
    public static string GetBundleRoot()
    {

        return Path.GetFullPath(Path.Combine(Application.dataPath, "../../资源包路径"));
    }
    string version = "2026-12-02-1428";
    private IEnumerator InitYooAsset()
    {
        YooAssets.Initialize();
        _package = YooAssets.CreatePackage("Textures");
        string packageRoot = Path.Combine(GetBundleRoot(), "离线包", "Textures");
        var options = new OfflinePlayModeOptions
        {
            BuiltinFileSystemParameters = FileSystemParameters.CreateDefaultBuiltinFileSystemParameters(packageRoot)
        };

        yield return _package.InitializePackageAsync(options);
        yield return _package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version, 60));
        Debug.Log("YooAsset 初始化成功");
    }
}
