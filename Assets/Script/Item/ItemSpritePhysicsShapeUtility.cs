#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace GameFramework
{
    internal static class ItemSpritePhysicsShapeUtility
    {
        private const float AlphaThreshold = 0.01f;
        private const float MinVertexSpacing = 5f;
        private const float MaxLineDeviation = 0.75f;

        private static readonly HashSet<string> s_pendingSpriteAssetPaths = new HashSet<string>();
        private static bool s_isGenerationQueued = false;

        public static void QueueGeneration(Sprite sprite)
        {
            QueueGeneration(sprite, false);
        }

        public static void ForceQueueGeneration(Sprite sprite)
        {
            QueueGeneration(sprite, true);
        }

        [MenuItem("Tools/GameFramework/Items/Force Regenerate Sprite Physics Shapes")]
        private static void ForceRegenerateAllItemSprites()
        {
            s_pendingSpriteAssetPaths.Clear();
            s_isGenerationQueued = false;
            ItemSpritePhysicsShapeGenerationCache.instance.Clear();

            HashSet<string> spriteAssetPaths = CollectAllItemSpriteAssetPaths();
            if (spriteAssetPaths.Count == 0)
            {
                Debug.Log("Item sprite physics shape force regeneration skipped: no item sprites were found.");
                return;
            }

            string[] assetPaths = new string[spriteAssetPaths.Count];
            spriteAssetPaths.CopyTo(assetPaths);

            try
            {
                for (int i = 0; i < assetPaths.Length; i++)
                {
                    string assetPath = assetPaths[i];
                    EditorUtility.DisplayProgressBar("Force Regenerate Sprite Physics Shapes", assetPath, (float)(i + 1) / assetPaths.Length);
                    EnsureConvexPhysicsShape(assetPath);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"Force regenerated sprite physics shapes for {assetPaths.Length} item sprite assets.");
        }

        private static void QueueGeneration(Sprite sprite, bool force)
        {
            if (sprite == null)
                return;

            string assetPath = AssetDatabase.GetAssetPath(sprite);
            if (string.IsNullOrWhiteSpace(assetPath))
                return;

            string sourceSignature = BuildSourceSignature(assetPath);
            if (!force && !ShouldGenerate(assetPath, sourceSignature))
                return;

            s_pendingSpriteAssetPaths.Add(assetPath);
            if (s_isGenerationQueued)
                return;

            s_isGenerationQueued = true;
            EditorApplication.delayCall += ProcessPendingGenerations;
        }

        private static HashSet<string> CollectAllItemSpriteAssetPaths()
        {
            HashSet<string> assetPaths = new HashSet<string>();
            string[] itemInfoGuids = AssetDatabase.FindAssets("t:ItemInfoData");
            for (int i = 0; i < itemInfoGuids.Length; i++)
            {
                string itemInfoPath = AssetDatabase.GUIDToAssetPath(itemInfoGuids[i]);
                ItemInfoData itemInfoData = AssetDatabase.LoadAssetAtPath<ItemInfoData>(itemInfoPath);
                if (itemInfoData == null || itemInfoData._itemInfos == null)
                    continue;

                for (int itemIndex = 0; itemIndex < itemInfoData._itemInfos.Length; itemIndex++)
                {
                    ItemInfo itemInfo = itemInfoData._itemInfos[itemIndex];
                    if (itemInfo == null || itemInfo._sprite == null)
                        continue;

                    string spriteAssetPath = AssetDatabase.GetAssetPath(itemInfo._sprite);
                    if (string.IsNullOrWhiteSpace(spriteAssetPath))
                        continue;

                    assetPaths.Add(spriteAssetPath);
                }
            }

            return assetPaths;
        }

        private static void ProcessPendingGenerations()
        {
            s_isGenerationQueued = false;
            if (s_pendingSpriteAssetPaths.Count == 0)
                return;

            string[] assetPaths = new string[s_pendingSpriteAssetPaths.Count];
            s_pendingSpriteAssetPaths.CopyTo(assetPaths);
            s_pendingSpriteAssetPaths.Clear();

            for (int i = 0; i < assetPaths.Length; i++)
            {
                EnsureConvexPhysicsShape(assetPaths[i]);
            }
        }

        private static bool ShouldGenerate(string assetPath, string sourceSignature)
        {
            if (string.IsNullOrWhiteSpace(sourceSignature))
                return true;

            return !ItemSpritePhysicsShapeGenerationCache.instance.IsUpToDate(assetPath, sourceSignature);
        }

        private static void EnsureConvexPhysicsShape(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null || importer.textureType != TextureImporterType.Sprite)
                return;

            bool restoreReadable = false;
            bool generationSucceeded = false;

            try
            {
                if (!importer.isReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                    restoreReadable = true;

                    importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null || importer.textureType != TextureImporterType.Sprite)
                        return;
                }

                generationSucceeded = GenerateConvexPhysicsShape(assetPath, importer);
            }
            finally
            {
                if (restoreReadable)
                {
                    TextureImporter restoreImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (restoreImporter != null && restoreImporter.isReadable)
                    {
                        restoreImporter.isReadable = false;
                        restoreImporter.SaveAndReimport();
                    }
                }
            }

            if (generationSucceeded)
                ItemSpritePhysicsShapeGenerationCache.instance.MarkGenerated(assetPath, BuildSourceSignature(assetPath));
        }

        private static bool GenerateConvexPhysicsShape(string assetPath, TextureImporter importer)
        {
            if (importer == null)
                return false;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();

            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
                return false;

            dataProvider.InitSpriteEditorDataProvider();

            ISpritePhysicsOutlineDataProvider outlineDataProvider = dataProvider.GetDataProvider<ISpritePhysicsOutlineDataProvider>();
            if (outlineDataProvider == null)
                return false;

            SpriteRect[] spriteRects = dataProvider.GetSpriteRects();
            if (spriteRects == null || spriteRects.Length == 0)
                return false;

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            bool hasChanges = false;
            for (int i = 0; i < assets.Length; i++)
            {
                Sprite sprite = assets[i] as Sprite;
                if (sprite == null)
                    continue;

                int spriteRectIndex = FindSpriteRectIndex(spriteRects, sprite);
                if (spriteRectIndex < 0)
                    continue;

                Vector2[] outline = BuildConvexOutline(sprite);
                if (outline.Length < 3)
                    outline = BuildRectOutline(sprite);

                outlineDataProvider.SetOutlines(spriteRects[spriteRectIndex].spriteID, new List<Vector2[]> { outline });
                hasChanges = true;
            }

            if (!hasChanges)
                return true;

            dataProvider.Apply();
            AssetDatabase.WriteImportSettingsIfDirty(assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return true;
        }

        private static string BuildSourceSignature(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
                return string.Empty;

            string fullAssetPath = Path.GetFullPath(assetPath);
            string metaPath = fullAssetPath + ".meta";

            long assetTicks = File.Exists(fullAssetPath) ? File.GetLastWriteTimeUtc(fullAssetPath).Ticks : 0L;
            long metaTicks = File.Exists(metaPath) ? File.GetLastWriteTimeUtc(metaPath).Ticks : 0L;
            return $"{assetTicks}:{metaTicks}";
        }

        private static int FindSpriteRectIndex(SpriteRect[] spriteRects, Sprite sprite)
        {
            if (spriteRects == null || sprite == null)
                return -1;

            for (int i = 0; i < spriteRects.Length; i++)
            {
                if (spriteRects[i].name == sprite.name)
                    return i;
            }

            return spriteRects.Length == 1 ? 0 : -1;
        }

        private static Vector2[] BuildConvexOutline(Sprite sprite)
        {
            HashSet<Vector2Int> boundaryPoints = CollectBoundaryPoints(sprite);
            if (boundaryPoints.Count == 0)
                return Array.Empty<Vector2>();

            List<Vector2Int> sortedPoints = new List<Vector2Int>(boundaryPoints);
            sortedPoints.Sort(CompareVector2Int);

            List<Vector2Int> hull = BuildHull(sortedPoints);
            if (hull.Count < 3)
                return Array.Empty<Vector2>();

            List<Vector2> outline = new List<Vector2>(hull.Count);
            for (int i = 0; i < hull.Count; i++)
            {
                outline.Add(hull[i]);
            }

            SimplifyOutline(outline);
            return outline.ToArray();
        }

        private static HashSet<Vector2Int> CollectBoundaryPoints(Sprite sprite)
        {
            HashSet<Vector2Int> points = new HashSet<Vector2Int>();
            Texture2D texture = sprite.texture;
            Rect rect = sprite.rect;
            if (texture == null || rect.width <= 0f || rect.height <= 0f)
                return points;

            int minX = Mathf.RoundToInt(rect.xMin);
            int minY = Mathf.RoundToInt(rect.yMin);
            int maxX = Mathf.RoundToInt(rect.xMax);
            int maxY = Mathf.RoundToInt(rect.yMax);

            for (int y = minY; y < maxY; y++)
            {
                int left = FindOpaqueX(texture, minX, maxX, y, true);
                if (left < 0)
                    continue;

                int right = FindOpaqueX(texture, minX, maxX, y, false);
                AddPixelCorners(points, sprite, left, y);
                if (right != left)
                    AddPixelCorners(points, sprite, right, y);
            }

            for (int x = minX; x < maxX; x++)
            {
                int bottom = FindOpaqueY(texture, minY, maxY, x, true);
                if (bottom < 0)
                    continue;

                int top = FindOpaqueY(texture, minY, maxY, x, false);
                AddPixelCorners(points, sprite, x, bottom);
                if (top != bottom)
                    AddPixelCorners(points, sprite, x, top);
            }

            return points;
        }

        private static int FindOpaqueX(Texture2D texture, int minX, int maxX, int y, bool searchFromLeft)
        {
            if (searchFromLeft)
            {
                for (int x = minX; x < maxX; x++)
                {
                    if (IsOpaque(texture, x, y))
                        return x;
                }

                return -1;
            }

            for (int x = maxX - 1; x >= minX; x--)
            {
                if (IsOpaque(texture, x, y))
                    return x;
            }

            return -1;
        }

        private static int FindOpaqueY(Texture2D texture, int minY, int maxY, int x, bool searchFromBottom)
        {
            if (searchFromBottom)
            {
                for (int y = minY; y < maxY; y++)
                {
                    if (IsOpaque(texture, x, y))
                        return y;
                }

                return -1;
            }

            for (int y = maxY - 1; y >= minY; y--)
            {
                if (IsOpaque(texture, x, y))
                    return y;
            }

            return -1;
        }

        private static bool IsOpaque(Texture2D texture, int x, int y)
        {
            return texture.GetPixel(x, y).a > AlphaThreshold;
        }

        private static void AddPixelCorners(HashSet<Vector2Int> points, Sprite sprite, int x, int y)
        {
            Rect rect = sprite.rect;
            Vector2 pivot = sprite.pivot;

            int localX = Mathf.RoundToInt(x - rect.xMin - pivot.x);
            int localY = Mathf.RoundToInt(y - rect.yMin - pivot.y);

            points.Add(new Vector2Int(localX, localY));
            points.Add(new Vector2Int(localX + 1, localY));
            points.Add(new Vector2Int(localX + 1, localY + 1));
            points.Add(new Vector2Int(localX, localY + 1));
        }

        private static Vector2[] BuildRectOutline(Sprite sprite)
        {
            Rect rect = sprite.rect;
            Vector2 pivot = sprite.pivot;

            return new[]
            {
                new Vector2(-pivot.x, -pivot.y),
                new Vector2(rect.width - pivot.x, -pivot.y),
                new Vector2(rect.width - pivot.x, rect.height - pivot.y),
                new Vector2(-pivot.x, rect.height - pivot.y),
            };
        }

        private static List<Vector2Int> BuildHull(List<Vector2Int> sortedPoints)
        {
            List<Vector2Int> lower = new List<Vector2Int>();
            for (int i = 0; i < sortedPoints.Count; i++)
            {
                Vector2Int point = sortedPoints[i];
                while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], point) <= 0)
                    lower.RemoveAt(lower.Count - 1);

                lower.Add(point);
            }

            List<Vector2Int> upper = new List<Vector2Int>();
            for (int i = sortedPoints.Count - 1; i >= 0; i--)
            {
                Vector2Int point = sortedPoints[i];
                while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], point) <= 0)
                    upper.RemoveAt(upper.Count - 1);

                upper.Add(point);
            }

            if (lower.Count > 0)
                lower.RemoveAt(lower.Count - 1);
            if (upper.Count > 0)
                upper.RemoveAt(upper.Count - 1);

            lower.AddRange(upper);
            return lower;
        }

        private static void SimplifyOutline(List<Vector2> outline)
        {
            if (outline == null || outline.Count < 4)
                return;

            bool removedVertex;
            do
            {
                removedVertex = RemoveRedundantVertices(outline);
            }
            while (removedVertex && outline.Count >= 4);
        }

        private static bool RemoveRedundantVertices(List<Vector2> outline)
        {
            for (int i = 0; i < outline.Count; i++)
            {
                if (outline.Count <= 3)
                    return false;

                Vector2 previous = outline[WrapIndex(i - 1, outline.Count)];
                Vector2 current = outline[i];
                Vector2 next = outline[WrapIndex(i + 1, outline.Count)];

                if (ShouldRemoveVertex(previous, current, next))
                {
                    outline.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        private static bool ShouldRemoveVertex(Vector2 previous, Vector2 current, Vector2 next)
        {
            float previousDistanceSqr = (current - previous).sqrMagnitude;
            float nextDistanceSqr = (next - current).sqrMagnitude;
            float spacingThresholdSqr = MinVertexSpacing * MinVertexSpacing;

            if (previousDistanceSqr <= spacingThresholdSqr || nextDistanceSqr <= spacingThresholdSqr)
                return true;

            float deviation = DistanceFromPointToSegment(current, previous, next);
            return deviation <= MaxLineDeviation;
        }

        private static int WrapIndex(int index, int count)
        {
            if (index < 0)
                return index + count;

            if (index >= count)
                return index - count;

            return index;
        }

        private static float DistanceFromPointToSegment(Vector2 point, Vector2 segmentStart, Vector2 segmentEnd)
        {
            Vector2 segment = segmentEnd - segmentStart;
            float segmentLengthSqr = segment.sqrMagnitude;
            if (segmentLengthSqr <= Mathf.Epsilon)
                return Vector2.Distance(point, segmentStart);

            float projection = Vector2.Dot(point - segmentStart, segment) / segmentLengthSqr;
            projection = Mathf.Clamp01(projection);

            Vector2 closestPoint = segmentStart + segment * projection;
            return Vector2.Distance(point, closestPoint);
        }

        private static int CompareVector2Int(Vector2Int left, Vector2Int right)
        {
            int xCompare = left.x.CompareTo(right.x);
            return xCompare != 0 ? xCompare : left.y.CompareTo(right.y);
        }

        private static int Cross(Vector2Int origin, Vector2Int a, Vector2Int b)
        {
            int abX = a.x - origin.x;
            int abY = a.y - origin.y;
            int acX = b.x - origin.x;
            int acY = b.y - origin.y;
            return abX * acY - abY * acX;
        }
    }

    [FilePath("UserSettings/ItemSpritePhysicsShapeGenerationCache.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ItemSpritePhysicsShapeGenerationCache : ScriptableSingleton<ItemSpritePhysicsShapeGenerationCache>
    {
        [Serializable]
        private struct Entry
        {
            public string _assetPath;
            public string _sourceSignature;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        public bool IsUpToDate(string assetPath, string sourceSignature)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || string.IsNullOrWhiteSpace(sourceSignature))
                return false;

            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                if (entry._assetPath != assetPath)
                    continue;

                return entry._sourceSignature == sourceSignature;
            }

            return false;
        }

        public void MarkGenerated(string assetPath, string sourceSignature)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || string.IsNullOrWhiteSpace(sourceSignature))
                return;

            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i]._assetPath != assetPath)
                    continue;

                Entry updatedEntry = _entries[i];
                updatedEntry._sourceSignature = sourceSignature;
                _entries[i] = updatedEntry;
                Save(true);
                return;
            }

            _entries.Add(new Entry
            {
                _assetPath = assetPath,
                _sourceSignature = sourceSignature,
            });
            Save(true);
        }

        public void Clear()
        {
            if (_entries.Count == 0)
                return;

            _entries.Clear();
            Save(true);
        }
    }
}
#endif