
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;

public class AutoSpriteAtlas : AssetPostprocessor
{
    #region 配置

    // 原始图片根目录
    private const string SourceRoot = "Assets/GameAssets/Textures";

    // 图集输出目录
    private const string AtlasRoot = "Assets/GameAssets/Atlas";

    // 图集名称前缀
    private const string AtlasPrefix = "Atlas_";

    // 是否启用自动生成
    private const bool AutoGenerate = true;

    private static bool _isQueued;
    private static bool _isProcessing;

    #endregion

    #region 资源监听

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (!AutoGenerate || _isProcessing)
            return;

        bool hasChanges =
            importedAssets.Any(IsSourcePath) ||
            deletedAssets.Any(IsSourcePath) ||
            movedAssets.Any(IsSourcePath) ||
            movedFromAssetPaths.Any(IsSourcePath);

        if (hasChanges)
            QueueGenerate();
    }

    private static bool IsSourcePath(string path)
    {
        return path == SourceRoot || path.StartsWith(SourceRoot + "/", StringComparison.Ordinal);
    }

    private static void QueueGenerate()
    {
        if (_isQueued)
            return;

        _isQueued = true;

        EditorApplication.delayCall += () =>
        {
            _isQueued = false;
            GenerateAll();
        };
    }

    #endregion

    #region 图集生成

    [MenuItem("Tools/Atlas/Generate All")]
    public static void GenerateAll()
    {
        if (_isProcessing)
            return;

        if (!AssetDatabase.IsValidFolder(SourceRoot))
            return;

        _isProcessing = true;

        try
        {
            EnsureFolder(AtlasRoot);

            var leafFolders = GetLeafFolders(SourceRoot);

            var expectedAtlases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string folder in leafFolders)
            {
                if (!ContainsSprite(folder))
                    continue;

                string atlasPath = GetAtlasPath(folder);

                if (!expectedAtlases.Add(atlasPath))
                {
                    Debug.LogError($"[AutoAtlas] 图集名称冲突: {folder}");
                    continue;
                }

                CreateAtlas(folder, atlasPath);
            }

            CheckUnusedAtlases(expectedAtlases);

            AssetDatabase.SaveAssets();
        }
        finally
        {
            _isProcessing = false;
        }
    }

    // 递归获取所有末级目录
    private static IEnumerable<string> GetLeafFolders(
        string folder)
    {
        string[] subFolders = AssetDatabase.GetSubFolders(folder);

        if (subFolders.Length == 0)
        {
            yield return folder;
            yield break;
        }

        foreach (string subFolder in subFolders)
        {
            foreach (string leaf in GetLeafFolders(subFolder))
            {
                yield return leaf;
            }
        }
    }

    // 判断目录中是否存在 Sprite
    private static bool ContainsSprite(string folder)
    {
        return AssetDatabase.FindAssets("t:Sprite", new[] { folder }).Length > 0;
    }

    // 根据相对目录生成图集路径
    private static string GetAtlasPath(string folder)
    {
        string relativePath = folder.Substring(SourceRoot.Length).TrimStart('/');

        if (string.IsNullOrEmpty(relativePath))
            relativePath = Path.GetFileName(SourceRoot);

        string atlasName = AtlasPrefix + relativePath.Replace('/', '_');

        return $"{AtlasRoot}/{atlasName}.spriteatlasv2";
    }

    private static void CreateAtlas(
        string folder,
        string atlasPath)
    {
        // 已有图集不重复创建，不覆盖已有配置
        if (File.Exists(atlasPath))
            return;

        var folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);

        if (folderAsset == null)
            return;

        // 创建 Sprite Atlas V2
        var atlas = new SpriteAtlasAsset();

        // 直接关联整个文件夹
        atlas.Add(new UnityEngine.Object[]
        {
            folderAsset
        });

        SpriteAtlasAsset.Save(atlas, atlasPath);

        AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);

        ConfigureAtlas(atlasPath);

        Debug.Log($"[AutoAtlas] 创建图集: {atlasPath}");
    }

    #endregion

    #region 图集参数

    private static void ConfigureAtlas(string atlasPath)
    {
        var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;

        if (importer == null)
            return;

        // 由 YooAsset 动态加载
        importer.includeInBuild = false;

        // 打包设置
        var packing = importer.packingSettings;

        packing.enableRotation = false;
        packing.enableTightPacking = false;
        packing.padding = 4;

        importer.packingSettings = packing;

        // 纹理设置
        var texture = importer.textureSettings;

        texture.readable = false;
        texture.generateMipMaps = false;
        texture.filterMode = FilterMode.Bilinear;
        texture.sRGB = true;

        importer.textureSettings = texture;

        importer.SaveAndReimport();
    }

    #endregion

    #region 辅助方法

    // 自动创建输出目录
    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');

        EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // 检查失效图集，只警告，不删除
    private static void CheckUnusedAtlases(HashSet<string> expectedAtlases)
    {
        string[] files = Directory.GetFiles(AtlasRoot, "*.spriteatlasv2", SearchOption.TopDirectoryOnly);

        foreach (string file in files)
        {
            string path = file.Replace('\\', '/');

            if (!Path.GetFileName(path).StartsWith(AtlasPrefix))
                continue;

            if (!expectedAtlases.Contains(path))
            {
                Debug.LogWarning($"[AutoAtlas] 请检查失效图集: {path}");
            }
        }
    }

    #endregion
}

