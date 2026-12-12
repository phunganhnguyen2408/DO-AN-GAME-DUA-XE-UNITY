#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using ForestMountainRacing;

namespace ForestMountainRacing.Editor
{
    public static class RacingCircuitBuilder
    {
        private const string Root = "Assets/ForestMountainRacing";
        private const string ScenePath = Root + "/Scenes/AlpineValley_RacingCircuit.unity";
        private static Transform world;
        private static Terrain terrain;
        private static Material grassMat, asphaltMat, kerbRedMat, kerbWhiteMat, rockMat, barkMat, pineMatA, pineMatB, pineMatC;
        private static Material roofMatA, roofMatB, wallMatA, wallMatB, concreteMat, metalMat, glassMat, roadLineMat;
        private static readonly System.Random rng = new System.Random(20261130);

        [MenuItem("Tools/Forest Mountain Racing/Build Alpine Valley Reference Scene")]
        public static void Build()
        {
            if (!EditorUtility.DisplayDialog("Build Alpine Valley Scene",
                "Tạo Scene mới theo ảnh núi Alps, thung lũng làng gỗ và cua chữ U. Scene hiện tại không bị ghi đè. Tiếp tục?", "Build Scene", "Cancel")) return;
            BuildSceneInternal();
        }

        public static void BuildFromFirstRun()
        {
            BuildSceneInternal();
        }

        private static void BuildSceneInternal()
        {
            EnsureFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new GameObject("ALPINE_VALLEY_RACING_WORLD").transform;
            AssetDatabase.Refresh();
            CreateMaterials();
            CreateTerrain();
            CreateMountains();
            CreateLighting();
            List<Vector3> road = CreateRoadPath();
            BuildRoad(road);
            BuildVillage();
            BuildForest();
            BuildGrandstand();
            BuildTracksideDetails();
            CreateCameras();
            ConfigureEnvironment();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Hoàn tất", "Đã tạo Scene: " + ScenePath + "\n\nMở Scene và nhấn Play để xem. Đây là bản dựng địa hình/kiến trúc procedural; chưa phải bản photogrammetry AAA và chưa được kiểm thử trực tiếp trên Quest.", "OK");
        }

        private static void EnsureFolders()
        {
            string[] folders = { Root, Root + "/Scenes", Root + "/Materials", Root + "/Textures", Root + "/Prefabs", Root + "/Meshes", Root + "/Terrain", Root + "/Scripts", Root + "/Editor", Root + "/Documentation" };
            foreach (string folder in folders)
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                string parent = System.IO.Path.GetDirectoryName(folder).Replace("\\", "/");
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
            }
        }

        private static Material MakeMaterial(string name, Color color, float metallic = 0f, float smoothness = .25f)
        {
            string path = Root + "/Materials/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            return m;
        }

        private static void CreateMaterials()
        {
            grassMat = MakeMaterial("Alpine_Meadow", new Color(.25f, .30f, .16f));
            asphaltMat = MakeMaterial("Race_Asphalt", new Color(.19f, .20f, .20f), .05f, .32f);
            kerbRedMat = MakeMaterial("Kerb_Racing_Red", new Color(.72f, .055f, .035f));
            kerbWhiteMat = MakeMaterial("Kerb_Racing_White", new Color(.88f, .86f, .78f));
            rockMat = MakeMaterial("Mountain_Rock", new Color(.34f, .34f, .31f));
            barkMat = MakeMaterial("Pine_Bark", new Color(.22f, .13f, .075f));
            pineMatA = MakeMaterial("Pine_Needles_Dark", new Color(.045f, .105f, .065f));
            pineMatB = MakeMaterial("Pine_Needles_Mid", new Color(.075f, .16f, .095f));
            pineMatC = MakeMaterial("Pine_Needles_Light", new Color(.12f, .21f, .12f));
            roofMatA = MakeMaterial("Village_Roof_Terracotta", new Color(.28f, .105f, .055f));
            roofMatB = MakeMaterial("Village_Roof_Slate", new Color(.17f, .19f, .19f));
            wallMatA = MakeMaterial("Village_Wall_Cream", new Color(.61f, .53f, .40f));
            wallMatB = MakeMaterial("Village_Wall_Wood", new Color(.29f, .20f, .12f));
            concreteMat = MakeMaterial("Grandstand_Concrete", new Color(.34f, .35f, .34f));
            metalMat = MakeMaterial("Trackside_Metal", new Color(.35f, .39f, .40f), .72f, .55f);
            glassMat = MakeMaterial("Village_Glass", new Color(.12f, .19f, .21f), .15f, .8f);
            roadLineMat = MakeMaterial("Road_Edge_Line", new Color(.9f, .87f, .78f));

            // Seamless generated albedo maps give the scene more surface variation than flat colours.
            ApplyTexture(asphaltMat, "Alpine_Asphalt_Albedo.png", new Vector2(2f, 22f));
            ApplyTexture(grassMat, "Alpine_Meadow_Albedo.png", new Vector2(5f, 5f));
            ApplyTexture(rockMat, "Alpine_Rock_Albedo.png", new Vector2(3f, 3f));
            ApplyTexture(barkMat, "Alpine_Wood_Albedo.png", new Vector2(1f, 2f));
            ApplyTexture(wallMatA, "Alpine_Wood_Albedo.png", new Vector2(2f, 2f));
            ApplyTexture(wallMatB, "Alpine_Wood_Albedo.png", new Vector2(2f, 2f));
            ApplyTexture(roofMatA, "Alpine_Roof_Terracotta.png", new Vector2(2f, 2f));
        }

        private static void ApplyTexture(Material material, string fileName, Vector2 tiling)
        {
            string path = Root + "/Textures/Generated/" + fileName;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) return;
            material.mainTexture = texture;
            material.mainTextureScale = tiling;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        }

        private static float HeightAt(float x, float z)
        {
            float rolling = Mathf.PerlinNoise((x + 500f) * .012f, (z + 500f) * .012f) * 5.5f;
            float small = Mathf.PerlinNoise((x + 300f) * .055f, (z + 300f) * .055f) * 1.1f;
            float valley = Mathf.Exp(-Mathf.Pow((z - 6f) / 34f, 2f)) * 2.8f;
            float ridgeLeft = Mathf.Exp(-Mathf.Pow((x + 100f) / 23f, 2f)) * Mathf.Clamp((z + 65f) / 95f, .15f, 1f) * 18f;
            return rolling + small - valley + ridgeLeft;
        }

        private static void CreateTerrain()
        {
            TerrainData data = new TerrainData { heightmapResolution = 513, size = new Vector3(360f, 75f, 300f), alphamapResolution = 256 };
            float[,] heights = new float[513, 513];
            for (int z = 0; z < 513; z++)
            for (int x = 0; x < 513; x++)
            {
                float wx = (x / 512f - .5f) * data.size.x;
                float wz = (z / 512f - .5f) * data.size.z;
                float h = HeightAt(wx, wz);
                float edge = Mathf.Clamp01(Mathf.Min(x, z, 512 - x, 512 - z) / 35f);
                heights[z, x] = Mathf.Clamp01((h * edge + 2f) / data.size.y);
            }
            data.SetHeights(0, 0, heights);
            ConfigureTerrainLayers(data, heights);
            string terrainAssetPath = Root + "/Terrain/AlpineValley_TerrainData.asset";
            AssetDatabase.DeleteAsset(terrainAssetPath);
            AssetDatabase.CreateAsset(data, terrainAssetPath);
            GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.name = "Alpine_Valley_Terrain";
            terrainObject.transform.position = new Vector3(-180f, -1.5f, -150f);
            terrainObject.transform.SetParent(world);
            terrain = terrainObject.GetComponent<Terrain>();
            terrain.heightmapPixelError = 8;
            terrain.basemapDistance = 800;
            terrain.drawInstanced = true;
            terrain.materialTemplate = null;
            terrainObject.GetComponent<TerrainCollider>().terrainData = data;
        }

        private static void ConfigureTerrainLayers(TerrainData data, float[,] heights)
        {
            Texture2D grass = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Generated/Alpine_Meadow_Albedo.png");
            Texture2D rock = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Generated/Alpine_Rock_Albedo.png");
            Texture2D dirt = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Generated/Alpine_Dirt_Albedo.png");
            TerrainLayer grassLayer = CreateTerrainLayer("TerrainLayer_Alpine_Grass", grass, new Vector2(18f, 18f));
            TerrainLayer dirtLayer = CreateTerrainLayer("TerrainLayer_Alpine_Dirt", dirt, new Vector2(12f, 12f));
            TerrainLayer rockLayer = CreateTerrainLayer("TerrainLayer_Alpine_Rock", rock, new Vector2(14f, 14f));
            data.terrainLayers = new[] { grassLayer, dirtLayer, rockLayer };

            const int resolution = 256;
            float[,,] alpha = new float[resolution, resolution, 3];
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                int hx = Mathf.Clamp(Mathf.RoundToInt(x / (float)(resolution - 1) * 512f), 1, 511);
                int hz = Mathf.Clamp(Mathf.RoundToInt(z / (float)(resolution - 1) * 512f), 1, 511);
                float h = heights[hz, hx];
                float slope = Mathf.Max(Mathf.Abs(heights[hz + 1, hx] - heights[hz - 1, hx]), Mathf.Abs(heights[hz, hx + 1] - heights[hz, hx - 1])) * 180f;
                float rockWeight = Mathf.Clamp01((h - .13f) * 1.8f + slope * .65f);
                float dirtWeight = Mathf.Clamp01(.10f + slope * .24f + (1f - h) * .04f) * (1f - rockWeight);
                float grassWeight = Mathf.Max(.02f, 1f - rockWeight - dirtWeight);
                float sum = grassWeight + dirtWeight + rockWeight;
                alpha[z, x, 0] = grassWeight / sum;
                alpha[z, x, 1] = dirtWeight / sum;
                alpha[z, x, 2] = rockWeight / sum;
            }
            data.alphamapResolution = resolution;
            data.SetAlphamaps(0, 0, alpha);
        }

        private static TerrainLayer CreateTerrainLayer(string name, Texture2D texture, Vector2 tileSize)
        {
            string path = Root + "/Terrain/" + name + ".terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = texture;
            layer.tileSize = tileSize;
            layer.metallic = 0f;
            layer.smoothness = .12f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void CreateMountains()
        {
            // Layered ridge silhouettes form the distant Alpine mountain wall.
            for (int i = 0; i < 9; i++)
            {
                float x = -150f + i * 37f;
                float z = 112f + (float)rng.NextDouble() * 28f;
                float height = 42f + (float)rng.NextDouble() * 28f;
                float width = 30f + (float)rng.NextDouble() * 18f;
                CreateMountainPeak("Alpine_Peak_" + i, new Vector3(x, HeightAt(x, z), z), width, height, 23f + (float)rng.NextDouble() * 12f, i % 3 == 0);
            }
            // Forested dark ridge on the left side of the valley.
            for (int i = 0; i < 7; i++)
            {
                float x = -150f + i * 17f;
                CreateMountainPeak("Forest_Ridge_" + i, new Vector3(x, HeightAt(x, 70f), 70f), 27f, 24f + i % 3 * 5f, 18f, false);
            }
        }

        private static void CreateMountainPeak(string name, Vector3 center, float radius, float height, float depth, bool paleRock)
        {
            const int radial = 24, rings = 7;
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int y = 0; y <= rings; y++)
            {
                float t = y / (float)rings;
                float ringRadius = radius * Mathf.Pow(1f - t, .72f) * (0.72f + Mathf.PerlinNoise(y * .37f, center.x * .01f) * .48f);
                for (int a = 0; a < radial; a++)
                {
                    float angle = a * Mathf.PI * 2f / radial;
                    float n = Mathf.PerlinNoise((center.x + Mathf.Cos(angle) * radius) * .035f, (center.z + Mathf.Sin(angle) * radius) * .035f);
                    float jag = 1f + (n - .5f) * .32f;
                    vertices.Add(new Vector3(center.x + Mathf.Cos(angle) * ringRadius * jag, center.y + t * height, center.z + Mathf.Sin(angle) * ringRadius * jag * depth / radius));
                }
            }
            for (int y = 0; y < rings; y++)
            for (int a = 0; a < radial; a++)
            {
                int b = y * radial + a, c = y * radial + (a + 1) % radial, d = (y + 1) * radial + a, e = (y + 1) * radial + (a + 1) % radial;
                triangles.Add(b); triangles.Add(d); triangles.Add(c); triangles.Add(c); triangles.Add(d); triangles.Add(e);
            }
            Mesh mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            SaveMeshAsset(mesh, name + "_Mesh");
            GameObject go = new GameObject(name); go.transform.SetParent(world);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = paleRock ? MakeMaterial("Snowy_Limestone_" + name, new Color(.48f, .46f, .40f)) : rockMat;
        }

        private static void CreateLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.54f, .62f, .72f);
            RenderSettings.ambientEquatorColor = new Color(.36f, .39f, .31f);
            RenderSettings.ambientGroundColor = new Color(.16f, .17f, .13f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.59f, .62f, .59f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0017f;
            GameObject sun = new GameObject("Alpine_Golden_Hour_Sun"); sun.transform.SetParent(world);
            sun.transform.rotation = Quaternion.Euler(27f, -38f, 0f);
            Light light = sun.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.45f; light.color = new Color(1f, .86f, .69f); light.shadows = LightShadows.Soft; light.shadowStrength = .78f;
        }

        private static List<Vector3> CreateRoadPath()
        {
            // Long approach from the village, one broad downhill hairpin in the foreground, then an uphill exit.
            Vector3[] anchors = {
                new Vector3(12,0,122), new Vector3(2,0,95), new Vector3(-12,0,70), new Vector3(-30,0,49),
                new Vector3(-51,0,31), new Vector3(-73,0,10), new Vector3(-82,0,-14), new Vector3(-79,0,-39),
                new Vector3(-63,0,-57), new Vector3(-35,0,-63), new Vector3(-3,0,-60), new Vector3(25,0,-47),
                new Vector3(47,0,-26), new Vector3(56,0,0), new Vector3(60,0,29), new Vector3(75,0,54), new Vector3(102,0,77)
            };
            List<Vector3> result = new List<Vector3>();
            for (int i = 0; i < anchors.Length - 1; i++)
            {
                Vector3 p0 = anchors[Mathf.Max(i - 1, 0)], p1 = anchors[i], p2 = anchors[i + 1], p3 = anchors[Mathf.Min(i + 2, anchors.Length - 1)];
                for (int j = 0; j < 9; j++)
                {
                    float t = j / 9f;
                    Vector3 p = .5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
                    p.y = GroundY(p.x, p.z) + .32f;
                    result.Add(p);
                }
            }
            Vector3 last = anchors[anchors.Length - 1]; last.y = GroundY(last.x, last.z) + .32f; result.Add(last);
            return result;
        }

        private static float GroundY(float x, float z)
        {
            if (terrain == null) return HeightAt(x, z);
            Vector3 p = new Vector3(x, 0, z);
            return terrain.SampleHeight(p) + terrain.transform.position.y;
        }

        private static Vector3 Side(List<Vector3> path, int i)
        {
            Vector3 tangent = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            return Vector3.Cross(Vector3.up, tangent).normalized;
        }

        private static Mesh MakeRibbon(List<Vector3> path, float halfWidth, float yOffset)
        {
            int n = path.Count;
            Vector3[] v = new Vector3[n * 2]; Vector2[] uv = new Vector2[n * 2]; int[] tris = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                Vector3 side = Side(path, i) * halfWidth;
                v[i * 2] = path[i] + side + Vector3.up * yOffset; v[i * 2 + 1] = path[i] - side + Vector3.up * yOffset;
                uv[i * 2] = new Vector2(0, i * .13f); uv[i * 2 + 1] = new Vector2(1, i * .13f);
            }
            int k = 0;
            for (int i = 0; i < n - 1; i++) { int a = i * 2; tris[k++] = a; tris[k++] = a + 1; tris[k++] = a + 2; tris[k++] = a + 1; tris[k++] = a + 3; tris[k++] = a + 2; }
            Mesh mesh = new Mesh { name = "Alpine_Racing_Ribbon" }; mesh.vertices = v; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMeshAsset(mesh, "Alpine_Racing_Ribbon_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        private static GameObject AddRibbon(string name, List<Vector3> path, float width, float y, Material material)
        {
            GameObject go = new GameObject(name); go.transform.SetParent(world);
            Mesh mesh = MakeRibbon(path, width, y); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
            MeshCollider collider = go.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; return go;
        }

        private static void BuildRoad(List<Vector3> path)
        {
            AddRibbon("Race_Track_Asphalt_Continuous", path, 6.4f, .08f, asphaltMat);
            AddRibbon("Road_Outer_Edge_Left", OffsetPath(path, 6.05f), .12f, .13f, roadLineMat);
            AddRibbon("Road_Outer_Edge_Right", OffsetPath(path, -6.05f), .12f, .13f, roadLineMat);
            // Kerbs are placed on the inside of the main hairpin, with short alternating blocks.
            for (int i = 20; i < path.Count - 16; i += 2)
            {
                Vector3 side = Side(path, i);
                bool inner = path[i].x < -5f;
                Vector3 pos = path[i] + side * (inner ? -6.55f : 6.55f) + Vector3.up * .22f;
                GameObject kerb = GameObject.CreatePrimitive(PrimitiveType.Cube); kerb.name = (i % 4 == 0 ? "Kerb_Red" : "Kerb_White"); kerb.transform.SetParent(world); kerb.transform.position = pos;
                Vector3 tangent = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                kerb.transform.rotation = Quaternion.LookRotation(tangent); kerb.transform.localScale = new Vector3(.55f, .18f, 1.15f); kerb.GetComponent<Renderer>().sharedMaterial = i % 4 == 0 ? kerbRedMat : kerbWhiteMat;
            }
            BuildBarriers(path, 1); BuildBarriers(path, -1);
        }

        private static List<Vector3> OffsetPath(List<Vector3> path, float amount)
        {
            List<Vector3> result = new List<Vector3>(path.Count);
            for (int i = 0; i < path.Count; i++) result.Add(path[i] + Side(path, i) * amount);
            return result;
        }

        private static void BuildBarriers(List<Vector3> path, int sideSign)
        {
            for (int i = 4; i < path.Count - 3; i += 5)
            {
                Vector3 side = Side(path, i) * sideSign; Vector3 pos = path[i] + side * 8.3f + Vector3.up * .72f;
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.name = "Guardrail_Post"; post.transform.SetParent(world); post.transform.position = pos; post.transform.localScale = new Vector3(.13f, 1.1f, .16f); post.GetComponent<Renderer>().sharedMaterial = metalMat;
                Vector3 tangent = (path[i + 2] - path[i - 2]).normalized;
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube); rail.name = "Guardrail_Beam"; rail.transform.SetParent(world); rail.transform.position = pos + Vector3.up * .34f; rail.transform.rotation = Quaternion.LookRotation(tangent); rail.transform.localScale = new Vector3(.16f, .17f, 5.1f); rail.GetComponent<Renderer>().sharedMaterial = metalMat;
            }
        }

        private static GameObject CreatePinePrototype()
        {
            GameObject tree = new GameObject("Pine_Alpine_Procedural_Prototype");
            MeshFilter mf = tree.AddComponent<MeshFilter>(); MeshRenderer mr = tree.AddComponent<MeshRenderer>();
            Mesh mesh = BuildPineMesh(); mf.sharedMesh = mesh; mr.sharedMaterials = new[] { barkMat, pineMatA, pineMatB, pineMatC };
            return tree;
        }

        private static Mesh BuildPineMesh()
        {
            List<Vector3> vertices = new List<Vector3>(); List<int>[] sub = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            List<Vector3> normals = new List<Vector3>();
            AddTrunk(vertices, sub[0], 12, .24f, 8.5f);
            for (int layer = 0; layer < 7; layer++)
            {
                float y = 2.0f + layer * .88f; float radius = 2.15f * (1f - layer / 8.3f); int mat = 1 + layer % 3;
                for (int branch = 0; branch < 8; branch++)
                {
                    float a = branch * Mathf.PI * 2f / 8f + layer * .31f;
                    Vector3 start = new Vector3(Mathf.Cos(a) * .12f, y, Mathf.Sin(a) * .12f);
                    Vector3 end = new Vector3(Mathf.Cos(a) * radius, y - .18f, Mathf.Sin(a) * radius);
                    AddBranch(vertices, sub[0], start, end, .075f * (1f - layer * .07f));
                    AddNeedleBough(vertices, sub[mat], end, a, radius * .48f, .18f + (float)rng.NextDouble() * .08f);
                }
            }
            Mesh mesh = new Mesh { name = "Detailed_Alpine_Pine_Mesh" }; mesh.indexFormat = IndexFormat.UInt32; mesh.SetVertices(vertices);
            for (int i = 0; i < sub.Length; i++) mesh.SetTriangles(sub[i], i);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMeshAsset(mesh, "Detailed_Alpine_Pine_Mesh");
        }

        private static void AddTrunk(List<Vector3> v, List<int> t, int sides, float radius, float height)
        {
            int start = v.Count;
            for (int y = 0; y < 5; y++) { float h = y / 4f; float r = radius * (1f - h * .82f); for (int a = 0; a < sides; a++) { float ang = a * Mathf.PI * 2f / sides; v.Add(new Vector3(Mathf.Cos(ang) * r, h * height, Mathf.Sin(ang) * r)); } }
            for (int y = 0; y < 4; y++) for (int a = 0; a < sides; a++) { int p = start + y * sides + a, q = start + y * sides + (a + 1) % sides, r = p + sides, s = q + sides; t.Add(p); t.Add(r); t.Add(q); t.Add(q); t.Add(r); t.Add(s); }
        }

        private static void AddBranch(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = (b - a).normalized; Vector3 u = Vector3.Cross(d, Vector3.up).normalized; if (u.sqrMagnitude < .01f) u = Vector3.right; Vector3 w = Vector3.Cross(d, u).normalized; int start = v.Count;
            for (int end = 0; end < 2; end++) { Vector3 c = end == 0 ? a : b; float r = end == 0 ? radius : radius * .45f; for (int k = 0; k < 5; k++) { float ang = k * Mathf.PI * 2f / 5f; v.Add(c + (u * Mathf.Cos(ang) + w * Mathf.Sin(ang)) * r); } }
            for (int k = 0; k < 5; k++) { int p = start + k, q = start + (k + 1) % 5; t.Add(p); t.Add(p + 5); t.Add(q); t.Add(q); t.Add(p + 5); t.Add(q + 5); }
        }

        private static void AddNeedleBough(List<Vector3> v, List<int> t, Vector3 center, float angle, float length, float thickness)
        {
            Vector3 axis = new Vector3(Mathf.Cos(angle), .35f, Mathf.Sin(angle)).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, axis).normalized;
            Vector3 tip = center + axis * length + Vector3.up * thickness;
            Vector3[] pts = { center - side * thickness, center + side * thickness, center + up * thickness, tip, center - up * thickness };
            int s = v.Count; v.AddRange(pts);
            t.Add(s); t.Add(s + 1); t.Add(s + 3); t.Add(s + 1); t.Add(s + 2); t.Add(s + 3); t.Add(s + 2); t.Add(s + 4); t.Add(s + 3); t.Add(s + 4); t.Add(s); t.Add(s + 3);
        }

        private static void BuildForest()
        {
            List<GameObject> importedTreeModels = FindImportedModels(new[] { "tree", "pine", "conifer", "spruce", "fir" });
            GameObject fallbackPrefab = null;
            if (importedTreeModels.Count == 0)
            {
                GameObject prototype = CreatePinePrototype();
                string prefabPath = Root + "/Prefabs/Alpine_Pine_Prototype.prefab";
                PrefabUtility.SaveAsPrefabAsset(prototype, prefabPath);
                UnityEngine.Object.DestroyImmediate(prototype);
                fallbackPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Debug.LogWarning("Chưa tìm thấy model cây CC0 đã import. Scene sẽ dùng cây procedural tạm. Hãy dùng Tools > Forest Mountain Racing > Import CC0 Asset Folder để thêm model thật.");
            }
            int placed = 0;
            // Dense forested slopes at left and rear; preserve the open valley and village sightline.
            for (int i = 0; i < 560; i++)
            {
                float x = UnityEngine.Random.Range(-170f, 170f); float z = UnityEngine.Random.Range(-135f, 135f);
                bool leftForest = x < -78f && z > -85f;
                bool backForest = z > 77f;
                bool valleyTree = x > 85f && z > 5f;
                if (!leftForest && !backForest && !valleyTree) continue;
                if (z > -68f && z < 42f && x > -55f && x < 92f) continue;
                if (DistanceToRoadApprox(x, z) < 14f) continue;
                float y = GroundY(x, z);
                GameObject source = importedTreeModels.Count > 0 ? importedTreeModels[UnityEngine.Random.Range(0, importedTreeModels.Count)] : fallbackPrefab;
                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(source);
                tree.name = "Alpine_Tree_" + placed++; tree.transform.SetParent(world); tree.transform.position = new Vector3(x, y, z);
                GameObjectUtility.SetStaticEditorFlags(tree, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                float scale = importedTreeModels.Count > 0 ? UnityEngine.Random.Range(.72f, 1.12f) : UnityEngine.Random.Range(1.6f, 3.1f);
                tree.transform.localScale = new Vector3(scale * UnityEngine.Random.Range(.92f, 1.08f), scale, scale * UnityEngine.Random.Range(.92f, 1.08f));
                tree.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0);
            }
        }

        private static List<GameObject> FindImportedModels(string[] keywords)
        {
            List<GameObject> models = new List<GameObject>();
            string folder = Root + "/ExternalAssets/Imported";
            if (!AssetDatabase.IsValidFolder(folder)) return models;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string lower = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool match = false;
                foreach (string keyword in keywords) if (lower.Contains(keyword)) { match = true; break; }
                if (!match) continue;
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model != null) models.Add(model);
            }
            return models;
        }

        private static float DistanceToRoadApprox(float x, float z)
        {
            // Exclusion zone for the foreground road and the central village.
            float d1 = Vector2.Distance(new Vector2(x, z), new Vector2(-40, -38));
            float d2 = Vector2.Distance(new Vector2(x, z), new Vector2(-5, 60));
            return Mathf.Min(d1, d2);
        }

        private static void BuildVillage()
        {
            Vector3[] centers = {
                new Vector3(10,0,54), new Vector3(23,0,60), new Vector3(38,0,66), new Vector3(52,0,57),
                new Vector3(67,0,69), new Vector3(82,0,56), new Vector3(95,0,73), new Vector3(31,0,82),
                new Vector3(52,0,91), new Vector3(73,0,91), new Vector3(100,0,98), new Vector3(5,0,85),
                new Vector3(-12,0,65), new Vector3(113,0,48), new Vector3(119,0,83)
            };
            for (int i = 0; i < centers.Length; i++) CreateAlpineHouse("Village_House_" + i, centers[i], i % 3 == 0 ? roofMatB : roofMatA, i % 2 == 0 ? wallMatA : wallMatB, UnityEngine.Random.Range(.82f, 1.18f));
            // A few farm sheds on the meadow edges.
            CreateAlpineHouse("Meadow_Cottage_A", new Vector3(-105, 0, -4), roofMatA, wallMatB, .82f);
            CreateAlpineHouse("Meadow_Cottage_B", new Vector3(128, 0, -34), roofMatB, wallMatA, .9f);
        }

        private static void CreateAlpineHouse(string name, Vector3 p, Material roof, Material wall, float scale)
        {
            p.y = GroundY(p.x, p.z);
            GameObject house = new GameObject(name); house.transform.SetParent(world); house.transform.position = p; house.transform.localScale = Vector3.one * scale; house.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0);
            AddBox(house.transform, "Stone_Foundation", new Vector3(0, .35f, 0), new Vector3(8.2f, .7f, 6.8f), rockMat);
            AddBox(house.transform, "Timber_Walls", new Vector3(0, 2.25f, 0), new Vector3(7.8f, 3.3f, 6.4f), wall);
            // Gable roof made from two sloped mesh planes rather than a primitive cube.
            CreateRoofPlane(house.transform, new Vector3(0, 4.2f, 0), new Vector3(-4.7f, 0, 0), new Vector3(0, 2.5f, 0), new Vector3(0, 0, 7.7f), roof);
            CreateRoofPlane(house.transform, new Vector3(0, 4.2f, 0), new Vector3(4.7f, 0, 0), new Vector3(0, 2.5f, 0), new Vector3(0, 0, 7.7f), roof);
            for (int side = -1; side <= 1; side += 2)
            {
                AddBox(house.transform, "Window", new Vector3(side * 3.94f, 2.55f, .4f), new Vector3(.08f, 1.0f, 1.15f), glassMat);
                AddBox(house.transform, "Window_Frame", new Vector3(side * 4.0f, 2.55f, .4f), new Vector3(.12f, 1.2f, 1.35f), barkMat);
            }
            AddBox(house.transform, "Front_Door", new Vector3(0, 1.55f, -3.25f), new Vector3(1.1f, 2.2f, .12f), barkMat);
            AddBox(house.transform, "Chimney", new Vector3(2.2f, 5.3f, 1.4f), new Vector3(.65f, 2.3f, .65f), rockMat);
        }

        private static void CreateRoofPlane(Transform parent, Vector3 origin, Vector3 across, Vector3 rise, Vector3 depth, Material material)
        {
            Vector3[] v = { origin, origin + across, origin + rise + depth, origin + rise + depth + across };
            Mesh mesh = new Mesh(); mesh.vertices = v; mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 }; mesh.RecalculateNormals();
            mesh = SaveMeshAsset(mesh, "Roof_Panel_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            GameObject go = new GameObject("Pitched_Roof_Panel"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void AddBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material material)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.transform.SetParent(parent, false); g.transform.localPosition = localPos; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void BuildGrandstand()
        {
            Vector3 basePos = new Vector3(-91f, GroundY(-91f, -31f), -31f);
            GameObject stand = new GameObject("Spectator_Grandstand"); stand.transform.SetParent(world); stand.transform.position = basePos; stand.transform.rotation = Quaternion.Euler(0, -12, 0);
            for (int row = 0; row < 6; row++)
            {
                AddBox(stand.transform, "Concrete_Tier", new Vector3(0, row * .58f, row * .95f), new Vector3(25, .45f, 1.2f), concreteMat);
                for (int seat = 0; seat < 18; seat++) AddBox(stand.transform, "Seat", new Vector3(-11.5f + seat * 1.35f, row * .58f + .3f, row * .95f), new Vector3(.75f, .32f, .48f), metalMat);
            }
            for (int i = 0; i < 5; i++) AddBox(stand.transform, "Support", new Vector3(-11 + i * 5.5f, 1.5f, 5.2f), new Vector3(.3f, 3.5f, .3f), metalMat);
        }

        private static void BuildTracksideDetails()
        {
            // Small service structures and a start/finish gantry.
            for (int i = 0; i < 5; i++)
            {
                GameObject van = GameObject.CreatePrimitive(PrimitiveType.Cube); van.name = "Service_Vehicle_Blockout"; van.transform.SetParent(world);
                van.transform.position = new Vector3(-126 + i * 7, GroundY(-126 + i * 7, -9) + .8f, -9 + (i % 2) * 5); van.transform.localScale = new Vector3(4.4f, 1.6f, 2.2f); van.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? wallMatA : metalMat;
            }
            Vector3 gate = new Vector3(-73, GroundY(-73, 10) + .2f, 10);
            AddBox(world, "Start_Gantry_Beam", gate + new Vector3(0, 6, 0), new Vector3(16, .45f, .55f), metalMat);
            AddBox(world, "Start_Gantry_Left", gate + new Vector3(-7.5f, 3, 0), new Vector3(.45f, 6, .55f), metalMat);
            AddBox(world, "Start_Gantry_Right", gate + new Vector3(7.5f, 3, 0), new Vector3(.45f, 6, .55f), metalMat);
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string fileName)
        {
            string path = Root + "/Meshes/" + fileName + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        private static void CreateCameras()
        {
            GameObject cameraObject = new GameObject("Aerial_Overview_Camera"); cameraObject.transform.SetParent(world);
            cameraObject.transform.position = new Vector3(6f, 118f, -172f);
            cameraObject.transform.rotation = Quaternion.Euler(29f, 0f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>(); camera.fieldOfView = 54f; camera.farClipPlane = 650f; camera.nearClipPlane = .3f; camera.depth = -1;
            cameraObject.AddComponent<AudioListener>(); cameraObject.AddComponent<DesktopFlyCamera>();
        }

        private static void ConfigureEnvironment()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                Material sky = new Material(skyShader);
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(.62f, .68f, .76f));
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 1.15f);
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.05f);
                RenderSettings.skybox = sky;
            }
            Camera.main?.gameObject.SetActive(true);
            QualitySettings.shadowDistance = 95f;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.antiAliasing = 2;
        }
    }
}
#endif
