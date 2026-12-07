using UnityEngine;

namespace MarbleRush
{
    /// <summary>Small helpers that build level geometry out of Unity primitives.</summary>
    public static class Shapes
    {
        public static GameObject Box(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 size,
            Material mat, bool collider = true, PhysicsMaterial physicsMat = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Setup(go, parent, name, localPos, localRot, size, mat);
            var col = go.GetComponent<BoxCollider>();
            if (!collider) Object.DestroyImmediate(col);
            else if (physicsMat != null) col.sharedMaterial = physicsMat;
            return go;
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 localPos, float radius, float height,
            Material mat, bool collider = true, PhysicsMaterial physicsMat = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            // Unity's cylinder is 2 units tall and 1 unit wide.
            Setup(go, parent, name, localPos, Quaternion.identity, new Vector3(radius * 2f, height * 0.5f, radius * 2f), mat);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
                if (physicsMat != null) mc.sharedMaterial = physicsMat;
            }
            return go;
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 localPos, float radius, Material mat,
            bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Setup(go, parent, name, localPos, Quaternion.identity, Vector3.one * radius * 2f, mat);
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Empty(Transform parent, string name, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        static void Setup(GameObject go, Transform parent, string name, Vector3 localPos, Quaternion localRot,
            Vector3 scale, Material mat)
        {
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        /// <summary>Creates a wire box outline (12 edges) using one LineRenderer.</summary>
        public static LineRenderer WireBox(Transform parent, Vector3 size, Material mat, Color color, float width)
        {
            var go = Empty(parent, "Outline");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = color;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            SetWireBox(lr, size);
            return lr;
        }

        public static void SetWireBox(LineRenderer lr, Vector3 size)
        {
            float x = size.x * 0.5f, z = size.z * 0.5f, h = size.y;
            Vector3 b0 = new Vector3(-x, 0, -z), b1 = new Vector3(x, 0, -z), b2 = new Vector3(x, 0, z), b3 = new Vector3(-x, 0, z);
            Vector3 t0 = b0 + Vector3.up * h, t1 = b1 + Vector3.up * h, t2 = b2 + Vector3.up * h, t3 = b3 + Vector3.up * h;
            var pts = new[] { b0, b1, b2, b3, b0, t0, t1, b1, t1, t2, b2, t2, t3, b3, t3, t0 };
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
        }

        public static LineRenderer Circle(Transform parent, string name, float radius, Material mat, Color color,
            float width, int segments = 48)
        {
            var go = Empty(parent, name);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = color;
            lr.widthMultiplier = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.TransformZ;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lr.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            return lr;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }
    }
}
