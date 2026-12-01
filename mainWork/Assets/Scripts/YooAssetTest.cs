using System.Collections;
using System.IO;
using UnityEngine;
using YooAsset;

public class YooAssetTest:MonoBehaviour
{
    private void Start()
    {
        Debug.Log(Application.dataPath);
        string bundlePath = GetbundleRoot();
        Debug.Log(bundlePath);
    }
    public static string GetbundleRoot()
    {

        return Path.GetFullPath(Path.Combine(Application.dataPath, "../../资源包路径"));
    }

    private IEnumerator InitYooAsset()
    {
        YooAssets.Initialize();

    }
}
