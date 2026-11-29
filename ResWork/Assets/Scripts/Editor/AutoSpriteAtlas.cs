
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

public class AutoSpriteAtlas : AssetPostprocessor
{
    #region 配置

    // 原始图片根目录
    private const string SourceRoot = "Assets/Art/Textures";

    // 图集输出目录
    private const string AtlasRoot = "Assets/Art/Textures/Atlas";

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
            var generatedAtlasPaths = new List<string>();

            var expectedAtlases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string folder in leafFolders)
            {
                var sprites = GetSpritesInFolder(folder);

                if (sprites.Count == 0)
                    continue;

                string atlasPath = GetAtlasPath(folder);

                if (!expectedAtlases.Add(atlasPath))
                {
                    Debug.LogError($"[AutoAtlas] 图集名称冲突: {folder}");
                    continue;
                }

                CreateOrUpdateAtlas(folder, atlasPath, sprites);
                generatedAtlasPaths.Add(atlasPath);
            }

            CheckUnusedAtlases(expectedAtlases);
            PackGeneratedAtlases(generatedAtlasPaths);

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

    // 获取目录中所有 Sprite，用于判空和日志统计
    private static List<Sprite> GetSpritesInFolder(string folder)
    {
        var spriteGuids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
        var sprites = new List<Sprite>(spriteGuids.Length);
        var added = new HashSet<string>(StringComparer.Ordinal);

        foreach (string guid in spriteGuids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);

            foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>())
            {
                string spriteKey = $"{assetPath}:{sprite.name}";
                if (added.Add(spriteKey))
                    sprites.Add(sprite);
            }
        }

        return sprites;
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

    private static void CreateOrUpdateAtlas(
        string folder,
        string atlasPath,
        List<Sprite> sprites)
    {
        if (sprites == null || sprites.Count == 0)
            return;

        var folderAsset = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);
        if (folderAsset == null)
            return;

        var atlas = new SpriteAtlasAsset();

        // 直接关联整个文件夹，让 Inspector 里能直接看到来源目录
        atlas.Add(new UnityEngine.Object[] { folderAsset });

        SpriteAtlasAsset.Save(atlas, atlasPath);

        AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);

        ConfigureAtlas(atlasPath);

        Debug.Log($"[AutoAtlas] 已更新图集: {atlasPath}，来源目录: {folder}，Sprite 数量: {sprites.Count}");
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

    private static void PackGeneratedAtlases(List<string> atlasPaths)
    {
        if (atlasPaths == null || atlasPaths.Count == 0)
            return;

        var atlases = atlasPaths
            .Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>)
            .Where(atlas => atlas != null)
            .ToArray();

        if (atlases.Length == 0)
            return;

        SpriteAtlasUtility.PackAtlases(atlases, EditorUserBuildSettings.activeBuildTarget, false);
        AssetDatabase.Refresh();

        Debug.Log($"[AutoAtlas] 已打包图集预览，图集数量: {atlases.Length}");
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

