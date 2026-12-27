using UnityEngine;

namespace Vanlife
{
    public static class Make
    {
        static Mesh coneMesh;

        public static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 localPos, Vector3 localScale, Color c, float metallic = 0f, float smoothness = 0.25f)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mats.Lit(c, metallic, smoothness);
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Color c, float metallic = 0f, float smoothness = 0.25f)
        { return Prim(PrimitiveType.Cube, name, parent, pos, size, c, metallic, smoothness); }

        public static GameObject Cyl(string name, Transform parent, Vector3 pos, float radius, float height, Color c, float metallic = 0f, float smoothness = 0.25f)
        { return Prim(PrimitiveType.Cylinder, name, parent, pos, new Vector3(radius * 2f, height * 0.5f, radius * 2f), c, metallic, smoothness); }

        public static GameObject Ball(string name, Transform parent, Vector3 pos, Vector3 size, Color c, float metallic = 0f, float smoothness = 0.25f)
        { return Prim(PrimitiveType.Sphere, name, parent, pos, size, c, metallic, smoothness); }

        public static GameObject Cone(string name, Transform parent, Vector3 pos, float radius, float height, Color c)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = ConeMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Lit(c, 0f, 0.15f);
            return go;
        }

        public static Mesh ConeMesh()
        {
            if (coneMesh != null) return coneMesh;
            int seg = 10;
            Vector3[] v = new Vector3[seg + 2];
            v[0] = new Vector3(0f, 1f, 0f);
            for (int i = 0; i < seg; i++)
            {
                float a = (i / (float)seg) * Mathf.PI * 2f;
                v[1 + i] = new Vector3(0.5f * Mathf.Cos(a), 0f, 0.5f * Mathf.Sin(a));
            }
            v[seg + 1] = Vector3.zero;
            int[] tris = new int[seg * 6];
            int ti = 0;
            for (int i = 0; i < seg; i++)
            {
                int a = 1 + i;
                int b = 1 + (i + 1) % seg;
                tris[ti++] = 0; tris[ti++] = b; tris[ti++] = a;
                tris[ti++] = seg + 1; tris[ti++] = a; tris[ti++] = b;
            }
            Mesh m = new Mesh();
            m.vertices = v;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            coneMesh = m;
            return m;
        }

        public static void NoRay(GameObject go)
        {
            go.layer = 2;
            foreach (Transform c in go.transform) NoRay(c.gameObject);
        }

        public static void NoCollider(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        }

        public static void RemoveColliders(Transform t)
        {
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        }

        public static void StripChildColliders(GameObject go)
        {
            foreach (Transform c in go.transform) RemoveColliders(c);
        }

        public static GameObject Root(string name, Transform parent, Vector3 pos, Vector3 colliderSize, Vector3 colliderCenter)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = colliderSize;
            bc.center = colliderCenter;
            return go;
        }

        public static Light PointLight(string name, Transform parent, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
