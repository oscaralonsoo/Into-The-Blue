using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IntoTheBlue.EditorTools
{
    /// <summary>
    /// Crea la escena PlaceholderScene: el juego tal como esta (calibracion, mapas, comportamiento de peces,
    /// tiburon, menus), pero sin ningun asset acabado. Todo lo que se ve se sustituye por placeholders:
    /// - Modelos (peces, tiburon, medusa, corales, rocas, decoracion de los mapas, vida lejana): formas simples
    ///   (cubo, esfera o capsula) ajustadas a la caja del modelo original.
    /// - Materiales: copias sin texturas, de un color plano (el color medio del original).
    /// - UI: fuente por defecto de TextMesh Pro y un recuadro gris en lugar de iconos, fondos y botones.
    /// - Entorno: solo suelo, iluminacion (luz, rayos y causticas, quietos) y superficie del agua
    ///   (sin decoracion, particulas ni cambios de mapa).
    /// - Sin animaciones, estelas, sonidos ni efectos (brillo y destellos al tocar, celebraciones).
    ///   Al tocar un pez, desaparece en el acto. Los peces nadan siempre igual, sin cambiar de trayectoria al final.
    /// - Sin medusa. El tiburon llega sin indicaciones (ni senal ni texto) y no reacciona si roza la cabeza.
    /// El comportamiento de peces y tiburon y la calibracion son los del juego: los prefabs placeholder son
    /// copias de los originales con los mismos valores (si se ajusta el original, hay que volver a generar). No se toca: el rig del jugador (manos) ni la escena original.
    /// Se vuelve a generar desde el menu "Into The Blue > Crear escena placeholder".
    /// </summary>
    public static class PlaceholderSceneBuilder
    {
        private const string SourceScene = "Assets/Scenes/MainScene.unity";
        private const string TargetScene = "Assets/Scenes/PlaceholderScene.unity";
        private const string Root = "Assets/Placeholder";
        private const string DefaultFont = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        /// <summary>Carpetas cuyos prefabs se convierten (el rig del jugador se queda como esta).</summary>
        private static readonly string[] PrefabFolders = { "Assets/Prefabs", "Assets/Environment/Maps/Prefabs" };
        private static readonly string[] SkipPrefabs = { "Player(XROrigin)" };
        /// <summary>ScriptableObjects que apuntan a prefabs, sprites o materiales: se copian y se cambian sus referencias.</summary>
        private static readonly string[] AssetFolders = { "Assets/Prefabs", "Assets/Environment/Maps" };

        /// <summary>Mas grande que esto (arena, superficie, horizonte) mantiene su forma; solo pierde texturas.</summary>
        private const float KeepShapeAbove = 25f;

        private enum Shape { Cube, Sphere, Capsule }

        // Original (GUID + id local) -> ruta y tipo de su equivalente placeholder.
        private static Dictionary<string, (string path, Type type)> map;
        private static Dictionary<string, Material> materials;
        private static Dictionary<string, Mesh> meshes;
        /// <summary>Archivos escritos en esta pasada: el resto de la carpeta se borra al final.</summary>
        private static HashSet<string> written;
        private static Sprite boxSprite;
        private static TMP_FontAsset font;

        [MenuItem("Into The Blue/Crear escena placeholder")]
        public static void Build()
        {
            map = new Dictionary<string, (string, Type)>();
            materials = new Dictionary<string, Material>();
            meshes = new Dictionary<string, Mesh>();
            written = new HashSet<string>();

            // Nada se borra y se vuelve a crear: se sobrescribe en el mismo archivo para que los GUID no cambien.
            // Si cambiaran, una escena ya abierta en el editor se quedaria con referencias rotas.
            foreach (string folder in new[] { "", "/Prefabs", "/Materials", "/Meshes", "/Data", "/UI" }) Folder(Root + folder);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DefaultFont);
            boxSprite = MakeBoxSprite();

            {
                // 1. Copias de los ScriptableObjects (catalogo de peces, mapas, textos e iconos).
                foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", AssetFolders))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset == null || asset is GameObject) continue;
                    // Mismo nombre: los mapas se guardan por nombre en los ajustes de cada paciente.
                    string copy = $"{Root}/Data/{Path.GetFileName(path)}";
                    var existing = AssetDatabase.LoadMainAssetAtPath(copy);
                    if (existing != null && existing.GetType() == asset.GetType()) EditorUtility.CopySerialized(asset, existing);
                    else { AssetDatabase.DeleteAsset(copy); AssetDatabase.CopyAsset(path, copy); }
                    written.Add(copy);
                    map[Key(asset)] = (copy, asset.GetType());
                }

                // 2. Copias de los prefabs (aun sin cambios).
                var variants = new List<string>();
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var original = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (original == null || SkipPrefabs.Contains(original.name)) continue;
                    string variantPath = $"{Root}/Prefabs/{original.name}_Placeholder.prefab";
                    // Copia independiente (no variante): asi se pueden quitar componentes e hijos sin problemas.
                    // Se regenera entera desde el original, con los mismos valores de comportamiento.
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(original);
                    PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                    PrefabUtility.SaveAsPrefabAsset(instance, variantPath);
                    written.Add(variantPath);
                    Object.DestroyImmediate(instance);
                    map[Key(original)] = (variantPath, typeof(GameObject));
                    foreach (Component c in original.GetComponentsInChildren<Component>(true))
                        if (c != null && c.gameObject == original) map[Key(c)] = (variantPath, c.GetType());
                    variants.Add(variantPath);
                }
            }
            AssetDatabase.SaveAssets();

            // 3. Dentro de cada variante y cada copia: formas, materiales, sprites, fuentes y referencias.
            foreach (string path in map.Values.Select(v => v.path).Distinct().Where(p => p.EndsWith(".asset")))
            {
                Object copy = AssetDatabase.LoadMainAssetAtPath(path);
                Remap(copy);
                if (copy is SeaMap) StripMap(copy);
            }
            foreach (string path in map.Values.Select(v => v.path).Distinct().Where(p => p.EndsWith(".prefab")))
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                foreach (Component c in contents.GetComponentsInChildren<Component>(true))
                    if (c != null) Remap(c);
                StripPrefab(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.SaveAssets();

            // 4. Escena: copia de la principal con todo cambiado.
            if (File.Exists(TargetScene))
            {
                File.Copy(SourceScene, TargetScene, true); // conserva el .meta y su GUID
                AssetDatabase.ImportAsset(TargetScene, ImportAssetOptions.ForceUpdate);
            }
            else AssetDatabase.CopyAsset(SourceScene, TargetScene);
            var scene = EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
            int changed = 0;
            foreach (GameObject go in scene.GetRootGameObjects())
                foreach (Component c in go.GetComponentsInChildren<Component>(true))
                    if (c != null && c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>(true) == null) // rig del jugador: igual
                        changed += Remap(c);
            foreach (GameObject go in scene.GetRootGameObjects()) StripScene(go);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuild(TargetScene);
            AssetDatabase.SaveAssets();
            RemoveLeftovers();
            Debug.Log($"[Placeholder] Escena creada en {TargetScene}: {changed} referencias cambiadas, " +
                      $"{map.Count(m => m.Value.path.EndsWith(".prefab") && m.Value.type == typeof(GameObject))} prefabs, " +
                      $"{materials.Count} materiales, {meshes.Count} formas.");
        }

        // ------------------------------------------------------------------
        // Referencias
        // ------------------------------------------------------------------

        private static int Remap(Object target)
        {
            var so = new SerializedObject(target);
            SerializedProperty property = so.GetIterator();
            int changed = 0;
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                // Enlaces internos de Unity (de que prefab sale una instancia, a que objeto pertenece...):
                // si se cambian, las instancias de prefab de la escena se rompen.
                if (InternalProperties.Contains(property.propertyPath)) continue;
                Object value = property.objectReferenceValue;
                if (value == null || !EditorUtility.IsPersistent(value)) continue;
                Object replacement = Replace(value, target);
                if (replacement != null && replacement != value)
                {
                    property.objectReferenceValue = replacement;
                    changed++;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static readonly HashSet<string> InternalProperties = new HashSet<string>
        {
            "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject", "m_Script", "m_Father"
        };

        private static Object Replace(Object value, Object owner)
        {
            string key = Key(value);
            if (key != null && map.TryGetValue(key, out var found)) return Resolve(found);
            if (IsUnderRoot(value)) return null;

            switch (value)
            {
                case TMP_FontAsset _:
                    return font;
                case Material m when m.shader != null && m.shader.name.StartsWith("TextMeshPro"):
                    return owner is TMP_Text && font != null ? font.material : null;
                case Material m:
                    return FlatMaterial(m);
                case Sprite _:
                    return boxSprite;
                case Mesh mesh when owner is MeshFilter filter:
                    return FitMesh(mesh, filter.GetComponent<Renderer>());
                default:
                    return null;
            }
        }

        private static bool IsUnderRoot(Object value) => AssetDatabase.GetAssetPath(value).StartsWith(Root + "/");

        private static string Key(Object obj) =>
            obj != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long id) ? guid + ":" + id : null;

        private static Object Resolve((string path, Type type) target)
        {
            if (target.type == typeof(GameObject)) return AssetDatabase.LoadAssetAtPath<GameObject>(target.path);
            if (typeof(Component).IsAssignableFrom(target.type))
                return AssetDatabase.LoadAssetAtPath<GameObject>(target.path)?.GetComponent(target.type);
            return AssetDatabase.LoadAssetAtPath(target.path, target.type);
        }

        // ------------------------------------------------------------------
        // Lo que se quita: animaciones, estelas, sonidos, efectos, medusa y la reaccion al rozar el tiburon
        // ------------------------------------------------------------------

        /// <summary>Mapas: solo suelo, luz y superficie, siempre con el aspecto de la escena (sin cambios ni fundidos).</summary>
        private static void StripMap(Object map)
        {
            var so = new SerializedObject(map);
            so.FindProperty("decoration").objectReferenceValue = null;
            so.FindProperty("useSceneLook").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StripPrefab(GameObject root)
        {
            Remove<TouchFeedback>(root);
            Remove<SpawnEffect>(root);
            Remove<FishTrail>(root);
            Remove<TrailRenderer>(root);
            Remove<AudioSource>(root);
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child != root.transform && child.name == "Trail" && child.childCount == 0 && child.GetComponents<Component>().Length == 1)
                    Object.DestroyImmediate(child.gameObject);
            foreach (ParticleSystem particles in root.GetComponentsInChildren<ParticleSystem>(true))
                if (particles.gameObject != root) particles.gameObject.SetActive(false);
            // Al tocarlo, el pez desaparece en el acto.
            // Movimiento regular: siempre el mismo y sin cambiar de trayectoria al final.
            foreach (TargetObject target in root.GetComponentsInChildren<TargetObject>(true))
            {
                Set(target, "touchedDestroyDelay", 0f);
                Set(target, "regularPath", true);
            }
            // Sin indicaciones cuando viene el tiburon: fuera su senal de aviso.
            if (root.GetComponent<Shark>() != null)
                foreach (AvoidSign sign in root.GetComponentsInChildren<AvoidSign>(true))
                    sign.gameObject.SetActive(false);
            foreach (Shark shark in root.GetComponentsInChildren<Shark>(true))
                Set(shark, "reactWhenGrazed", false);
        }

        private static void StripScene(GameObject root)
        {
            Remove<SessionAudio>(root);
            Remove<VoiceGuide>(root);
            Remove<Celebrations>(root);
            Remove<MenuSea>(root);
            Remove<UnderwaterParticles>(root);
            Remove<PictureLoop>(root);
            foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
                if (source.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>(true) == null) Object.DestroyImmediate(source);
            foreach (ParticleSystem particles in root.GetComponentsInChildren<ParticleSystem>(true))
                if (particles.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>(true) == null) particles.gameObject.SetActive(false);
            foreach (BubbleButton button in root.GetComponentsInChildren<BubbleButton>(true))
            {
                Set(button, "height", 0f);
                Set(button, "hoverScale", 1f);
            }
            foreach (UnderwaterEnvironment environment in root.GetComponentsInChildren<UnderwaterEnvironment>(true))
                Set(environment, "particleCount", 0);
            foreach (SessionHUD hud in root.GetComponentsInChildren<SessionHUD>(true))
                Set(hud, "sharkWarning", false);
            foreach (ObjectSpawner spawner in root.GetComponentsInChildren<ObjectSpawner>(true))
                Set(spawner, "jellyfishEnabled", false);
        }

        private static void Remove<T>(GameObject root) where T : Component
        {
            foreach (T component in root.GetComponentsInChildren<T>(true))
                if (component != null && component.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>(true) == null)
                    Object.DestroyImmediate(component);
        }

        private static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty property = so.FindProperty(field);
            if (property == null) { Debug.LogError($"[Placeholder] {target.GetType().Name} no tiene '{field}'"); return; }
            switch (value)
            {
                case bool b: property.boolValue = b; break;
                case int i: property.intValue = i; break;
                case float f: property.floatValue = f; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // Formas
        // ------------------------------------------------------------------

        private static Mesh FitMesh(Mesh source, Renderer renderer)
        {
            // Las mallas basicas de Unity (cubo, esfera, quad...) ya son placeholders.
            if (AssetDatabase.GetAssetPath(source).StartsWith("Library/") || source.bounds.size.magnitude < 1e-4f) return null;
            if (Mathf.Max(source.bounds.size.x, source.bounds.size.y, source.bounds.size.z) > KeepShapeAbove) return null;

            Shape shape = ShapeFor(source, renderer);
            string key = Key(source) + ":" + shape;
            if (meshes.TryGetValue(key, out Mesh cached)) return cached;

            PrimitiveType type = shape == Shape.Cube ? PrimitiveType.Cube : shape == Shape.Sphere ? PrimitiveType.Sphere : PrimitiveType.Capsule;
            var temp = GameObject.CreatePrimitive(type);
            Mesh primitive = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);

            Bounds target = source.bounds;
            Vector3 size = Vector3.Max(target.size, Vector3.one * 0.005f);
            // La capsula de Unity va a lo largo de Y: se gira hacia el eje mas largo del modelo.
            int longAxis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            Quaternion turn = shape != Shape.Capsule || longAxis == 1 ? Quaternion.identity
                : longAxis == 2 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(0f, 0f, 90f);

            Vector3[] vertices = primitive.vertices;
            Vector3[] normals = primitive.normals;
            var turned = new Bounds(turn * vertices[0], Vector3.zero);
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = turn * vertices[i];
                normals[i] = turn * normals[i];
                turned.Encapsulate(vertices[i]);
            }
            Vector3 scale = new Vector3(size.x / turned.size.x, size.y / turned.size.y, size.z / turned.size.z);
            var inverse = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = target.center + Vector3.Scale(vertices[i] - turned.center, scale);
                normals[i] = Vector3.Scale(normals[i], inverse).normalized;
            }

            var mesh = new Mesh { name = $"{source.name}_{shape}" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = primitive.uv;
            mesh.triangles = primitive.triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            mesh = Save(mesh, $"{Root}/Meshes/{Safe(mesh.name)}", ".asset");
            meshes[key] = mesh;
            return mesh;
        }

        private static Shape ShapeFor(Mesh mesh, Renderer renderer)
        {
            string name = (mesh.name + " " + AssetDatabase.GetAssetPath(mesh) + " " + (renderer != null ? renderer.name : "")).ToLowerInvariant();
            string shader = renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null
                ? renderer.sharedMaterial.shader.name.ToLowerInvariant() : "";
            if (Has(name, "puffer", "jelly", "bubble", "clam", "brain", "polyp", "egg", "orb") || shader.Contains("glow") || shader.Contains("bubble"))
                return Shape.Sphere;
            if (Has(name, "fish", "eel", "sardine", "shark", "manta", "ray", "whale", "turtle", "dolphin", "kelp", "seaweed", "tube", "column", "pillar")
                || shader.Contains("fish") || shader.Contains("sealife"))
                return Shape.Capsule;
            return Shape.Cube;
        }

        private static bool Has(string text, params string[] words) => words.Any(text.Contains);

        // ------------------------------------------------------------------
        // Materiales
        // ------------------------------------------------------------------

        /// <summary>Copia del material (mismo shader, asi los efectos de los scripts siguen funcionando)
        /// sin texturas y con el color medio que tenia.</summary>
        private static Material FlatMaterial(Material source)
        {
            string key = Key(source);
            if (key == null) return null;
            if (materials.TryGetValue(key, out Material cached)) return cached;

            var material = new Material(source) { name = source.name + "_Placeholder" };
            Texture main = MainTexture(source);
            Color average = main != null ? Average(main) : Color.white;
            foreach (string property in material.GetTexturePropertyNames())
                material.SetTexture(property, null);
            foreach (string property in new[] { "_BaseColor", "_Color", "_TintColor" })
                if (material.HasProperty(property))
                {
                    Color c = material.GetColor(property);
                    material.SetColor(property, new Color(c.r * average.r, c.g * average.g, c.b * average.b, c.a));
                }
            foreach (string property in new[] { "_Bump", "_BumpScale", "_Caustics" })
                if (material.HasProperty(property)) material.SetFloat(property, 0f);
            // Sin animaciones en los shaders (balanceo de peces, olas, algas, causticas y rayos quietos).
            // La iluminacion (rayos de luz y causticas en la arena) se queda.
            for (int i = 0; i < material.shader.GetPropertyCount(); i++)
            {
                string property = material.shader.GetPropertyName(i);
                var type = material.shader.GetPropertyType(i);
                if ((type == UnityEngine.Rendering.ShaderPropertyType.Float || type == UnityEngine.Rendering.ShaderPropertyType.Range)
                    && Has(property.ToLowerInvariant(), "speed", "swim", "sway", "wobble", "wavestrength"))
                    material.SetFloat(property, 0f);
            }

            material = Save(material, $"{Root}/Materials/{Safe(material.name)}", ".mat");
            materials[key] = material;
            return material;
        }

        private static Texture MainTexture(Material m)
        {
            foreach (string property in new[] { "_BaseMap", "_MainTex" })
                if (m.HasProperty(property) && m.GetTexture(property) != null) return m.GetTexture(property);
            return null;
        }

        private static Color Average(Texture texture)
        {
            var rt = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(texture, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            Color sum = Color.clear;
            float weight = 0f;
            foreach (Color c in read.GetPixels())
            {
                sum += new Color(c.r, c.g, c.b, 1f) * Mathf.Max(c.a, 0.05f);
                weight += Mathf.Max(c.a, 0.05f);
            }
            Object.DestroyImmediate(read);
            return weight > 0f ? sum / weight : Color.white;
        }

        // ------------------------------------------------------------------
        // UI
        // ------------------------------------------------------------------

        /// <summary>Recuadro blanco con borde gris, en nueve partes: sirve para fondos, botones e iconos.</summary>
        private static Sprite MakeBoxSprite()
        {
            const int size = 64, border = 3;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool edge = x < border || y < border || x >= size - border || y >= size - border;
                    texture.SetPixel(x, y, edge ? new Color(0.45f, 0.45f, 0.45f) : new Color(0.85f, 0.85f, 0.85f));
                }
            string path = Root + "/UI/Box.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            written.Add(path);
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(8, 8, 8, 8);
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------

        private static void AddToBuild(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = scenes.FindIndex(s => s.path == path);
            bool enabled = index >= 0 && scenes[index].enabled;
            if (index >= 0) scenes.RemoveAt(index);
            var guid = new GUID(AssetDatabase.AssetPathToGUID(path));
            scenes.Insert(index >= 0 ? index : scenes.Count, new EditorBuildSettingsScene(guid, enabled));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static string Safe(string name) => string.Join("_", name.Split(Path.GetInvalidFileNameChars()));

        /// <summary>Guarda en una ruta fija (con sufijo si dos piezas se llaman igual), sobrescribiendo lo que
        /// hubiera para conservar el GUID.</summary>
        private static T Save<T>(T asset, string pathWithoutExtension, string extension) where T : Object
        {
            string path = pathWithoutExtension + extension;
            for (int i = 1; written.Contains(path); i++) path = $"{pathWithoutExtension}_{i}{extension}";
            written.Add(path);

            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }
            EditorUtility.CopySerialized(asset, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(asset);
            return existing;
        }

        /// <summary>Borra lo que quedo de pasadas anteriores y ya no se usa.</summary>
        private static void RemoveLeftovers()
        {
            foreach (string guid in AssetDatabase.FindAssets("", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!AssetDatabase.IsValidFolder(path) && !written.Contains(path)) AssetDatabase.DeleteAsset(path);
            }
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
