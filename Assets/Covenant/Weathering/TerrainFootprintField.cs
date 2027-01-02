using System.Collections.Generic;
using UnityEngine;

namespace Covenant.Weathering
{
    public sealed class TerrainFootprintField : MonoBehaviour
    {
        const int Size = 512;
        const float Span = 48f;
        const float Interval = .15f;
        const float StepLength = .65f;
        static readonly int Mask = Shader.PropertyToID("_CovenantFootprintMask");
        static readonly int Region = Shader.PropertyToID("_CovenantFootprintRegion");
        static readonly int Wet = Shader.PropertyToID("_CovenantWetness");
        static readonly int Snow = Shader.PropertyToID("_CovenantSnow");
        static readonly int Rain = Shader.PropertyToID("_CovenantRainWetness");
        sealed class Track { public Vector3 last; public float distance; public bool left; }
        readonly Dictionary<Transform, Track> tracks = new Dictionary<Transform, Track>();
        readonly HashSet<Transform> seen = new HashSet<Transform>();
        readonly List<Transform> stale = new List<Transform>();
        Color32[] pixels, scratch;
        Texture2D texture;
        Vector2Int origin;
        bool initialized;
        float next, nextScan;
        IrenPlayer player;
        PopulationMember[] members;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Terrain Footprint Field");
            DontDestroyOnLoad(host);
            host.AddComponent<TerrainFootprintField>();
        }

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Interval;
            float wet = Mathf.Max(Shader.GetGlobalFloat(Wet), Shader.GetGlobalFloat(Rain));
            float snow = Shader.GetGlobalFloat(Snow);
            if (Mathf.Max(wet, snow) < .02f)
            {
                if (initialized) { initialized = false; tracks.Clear(); Shader.SetGlobalVector(Region, Vector4.zero); }
                return;
            }
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 1f;
                if (!player) player = FindObjectOfType<IrenPlayer>();
                members = FindObjectsOfType<PopulationMember>();
            }
            if (!player) return;
            if (!texture)
            {
                texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                pixels = new Color32[Size * Size];
                scratch = new Color32[pixels.Length];
            }
            Vector3 center = player.transform.position;
            float scale = Size / Span;
            var target = new Vector2Int(Mathf.FloorToInt(center.x * scale / 32f) * 32 - Size / 2,
                Mathf.FloorToInt(center.z * scale / 32f) * 32 - Size / 2);
            if (!initialized)
            {
                System.Array.Clear(pixels, 0, pixels.Length);
                origin = target;
                initialized = true;
            }
            else if (target != origin)
            {
                var delta = target - origin;
                System.Array.Clear(scratch, 0, scratch.Length);
                for (int y = 0; y < Size; y++)
                {
                    int sy = y + delta.y;
                    if (sy < 0 || sy >= Size) continue;
                    int x = Mathf.Max(0, -delta.x);
                    int count = Mathf.Min(Size, Size - delta.x) - x;
                    if (count > 0) System.Array.Copy(pixels, sy * Size + x + delta.x, scratch, y * Size + x, count);
                }
                var swap = pixels; pixels = scratch; scratch = swap;
                origin = target;
            }
            int fade = snow > .1f ? 1 : 2;
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].r > 0) pixels[i].r = (byte)Mathf.Max(0, pixels[i].r - fade);
            seen.Clear();
            Observe(player.transform);
            if (members != null)
                foreach (var member in members)
                    if (member && member.IsPresented && member.transform != player.transform &&
                        (member.transform.position - center).sqrMagnitude < Span * Span * .25f)
                        Observe(member.transform);
            stale.Clear();
            foreach (var pair in tracks) if (!seen.Contains(pair.Key)) stale.Add(pair.Key);
            foreach (var actor in stale) tracks.Remove(actor);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Shader.SetGlobalTexture(Mask, texture);
            Shader.SetGlobalVector(Region, new Vector4(origin.x / scale, origin.y / scale, 1f / Span, 1f));
        }

        void Observe(Transform actor)
        {
            if (!seen.Add(actor)) return;
            Vector3 p = actor.position;
            if (!tracks.TryGetValue(actor, out var track))
            {
                tracks.Add(actor, new Track { last = p });
                return;
            }
            Vector3 delta = p - track.last;
            track.last = p;
            delta.y = 0;
            float length = delta.magnitude;
            if (length > 3f) { track.distance = 0; return; }
            if (length < .025f) return;
            Vector3 forward = delta / length;
            float nextStep = StepLength - track.distance;
            while (nextStep <= length)
            {
                Vector3 point = p - forward * (length - nextStep);
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                point += right * (track.left ? -.105f : .105f);
                track.left = !track.left;
                Stamp(point, forward, right);
                nextStep += StepLength;
            }
            track.distance = Mathf.Repeat(track.distance + length, StepLength);
        }

        void Stamp(Vector3 p, Vector3 forward, Vector3 right)
        {
            // Reject airborne actors and non-terrain surfaces.
            if (!Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out var hit, 1.3f) ||
                !(hit.collider is TerrainCollider) || hit.normal.y < .55f) return;
            float scale = Size / Span;
            Vector2 center = new Vector2(hit.point.x * scale - origin.x, hit.point.z * scale - origin.y);
            int cx = Mathf.FloorToInt(center.x), cy = Mathf.FloorToInt(center.y);
            for (int y = Mathf.Max(0, cy - 3); y <= Mathf.Min(Size - 1, cy + 3); y++)
            for (int x = Mathf.Max(0, cx - 3); x <= Mathf.Min(Size - 1, cx + 3); x++)
            {
                Vector3 offset = new Vector3(x + .5f - center.x, 0, y + .5f - center.y) / scale;
                float u = Vector3.Dot(offset, right) / .075f;
                float v = Vector3.Dot(offset, forward) / .16f;
                float shape = u * u + v * v;
                byte value = (byte)Mathf.RoundToInt(255 * (1 - Mathf.SmoothStep(0, 1, shape)));
                int i = y * Size + x;
                if (value > pixels[i].r) pixels[i].r = value;
            }
        }

        void OnDestroy()
        {
            Shader.SetGlobalVector(Region, Vector4.zero);
            if (texture) Destroy(texture);
        }
    }
}
