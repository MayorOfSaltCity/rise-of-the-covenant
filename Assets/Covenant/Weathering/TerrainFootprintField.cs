using System.Collections.Generic;
using Covenant.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace Covenant.Weathering
{
    /// <summary>Bounded transient field. Uploads changed 32-pixel tiles on capable GPUs.</summary>
    public sealed class TerrainFootprintField : MonoBehaviour
    {
        const int Size = 512, Tile = 32, Tiles = Size / Tile, ActorBudget = 64;
        const float Span = 48f, Interval = .15f, StepLength = .65f;
        static readonly int Mask = Shader.PropertyToID("_CovenantFootprintMask");
        static readonly int Region = Shader.PropertyToID("_CovenantFootprintRegion");
        static readonly int Wet = Shader.PropertyToID("_CovenantWetness");
        static readonly int Snow = Shader.PropertyToID("_CovenantSnow");
        static readonly int Rain = Shader.PropertyToID("_CovenantRainWetness");
        static TerrainFootprintField instance;
        struct Track { public Vector3 last; public float distance; public bool left; }
        readonly Dictionary<Transform, Track> tracks = new Dictionary<Transform, Track>();
        readonly HashSet<Transform> seen = new HashSet<Transform>();
        readonly List<Transform> stale = new List<Transform>();
        readonly bool[] active = new bool[Tiles * Tiles], dirty = new bool[Tiles * Tiles];
        byte[] pixels, scratch, tilePixels;
        Texture2D staging, fallback;
        RenderTexture field;
        Vector2Int origin;
        bool initialized, changed;
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var host = new GameObject("Terrain Footprint Field");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<TerrainFootprintField>();
        }

        void Awake()
        {
            if (instance && instance != this) { enabled = false; Destroy(this); return; }
            instance = this;
        }

        void Allocate()
        {
            pixels = new byte[Size * Size]; scratch = new byte[pixels.Length];
            var required = CopyTextureSupport.Basic | CopyTextureSupport.DifferentTypes | CopyTextureSupport.TextureToRT;
            if ((SystemInfo.copyTextureSupport & required) == required && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8))
            {
                field = new RenderTexture(Size, Size, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
                { name = "Terrain footprint field", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                if (!field.Create()) { Destroy(field); field = null; }
            }
            if (field)
            {
                staging = new Texture2D(Tile, Tile, TextureFormat.R8, false, true);
                tilePixels = new byte[Tile * Tile];
            }
            else fallback = new Texture2D(Size, Size, TextureFormat.R8, false, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Interval;
            float wet = Mathf.Max(Shader.GetGlobalFloat(Wet), Shader.GetGlobalFloat(Rain));
            float snow = Shader.GetGlobalFloat(Snow);
            var player = TerrainFootprintActor.Player;
            if (Mathf.Max(wet, snow) < .02f || !player)
            {
                initialized = false; tracks.Clear(); Shader.SetGlobalVector(Region, Vector4.zero);
                return;
            }
            if (pixels == null) Allocate();
            if (field && !field.IsCreated())
            {
                if (!field.Create()) { Destroy(field); field = null; }
                initialized = false;
            }
            Vector3 center = player.transform.position;
            float scale = Size / Span;
            var target = new Vector2Int(Mathf.FloorToInt(center.x * scale / Tile) * Tile - Size / 2,
                Mathf.FloorToInt(center.z * scale / Tile) * Tile - Size / 2);
            changed = false;
            if (!initialized)
            {
                System.Array.Clear(pixels, 0, pixels.Length);
                System.Array.Clear(active, 0, active.Length);
                origin = target; initialized = true; DirtyAll();
            }
            else if (target != origin)
            {
                var delta = target - origin;
                bool occupied = false;
                foreach (bool tile in active) occupied |= tile;
                if (occupied)
                {
                    System.Array.Clear(scratch, 0, scratch.Length);
                    for (int y = 0; y < Size; y++)
                    {
                        int sy = y + delta.y;
                        if (sy < 0 || sy >= Size) continue;
                        int x = Mathf.Max(0, -delta.x);
                        int count = Mathf.Min(Size, Size - delta.x) - x;
                        if (count > 0) System.Array.Copy(pixels, sy * Size + x + delta.x, scratch, y * Size + x, count);
                    }
                    var swap = pixels; pixels = scratch; scratch = swap; origin = target;
                    // Recentring must also clear newly exposed GPU tiles.
                    for (int i = 0; i < active.Length; i++) active[i] = true;
                    DirtyAll();
                }
                else origin = target; // An empty field stays empty when its world origin changes.
            }
            int fade = snow > .1f ? 1 : 2;
            for (int tile = 0; tile < active.Length; tile++)
            {
                if (!active[tile]) continue;
                bool remains = false, faded = false;
                int x0 = tile % Tiles * Tile, y0 = tile / Tiles * Tile;
                for (int y = y0; y < y0 + Tile; y++)
                for (int x = x0; x < x0 + Tile; x++)
                {
                    int i = y * Size + x;
                    if (pixels[i] == 0) continue;
                    pixels[i] = (byte)Mathf.Max(0, pixels[i] - fade);
                    remains |= pixels[i] != 0; faded = true;
                }
                active[tile] = remains;
                if (faded) { dirty[tile] = true; changed = true; }
            }
            seen.Clear(); Observe(player.transform);
            foreach (var actor in TerrainFootprintActor.Active)
            {
                if (seen.Count >= ActorBudget) break;
                if (actor && actor != player && (actor.transform.position - center).sqrMagnitude < Span * Span * .25f)
                    Observe(actor.transform);
            }
            stale.Clear();
            foreach (var pair in tracks) if (!seen.Contains(pair.Key)) stale.Add(pair.Key);
            foreach (var actor in stale) tracks.Remove(actor);
            if (changed) Upload();
            Shader.SetGlobalTexture(Mask, field ? (Texture)field : fallback);
            Shader.SetGlobalVector(Region, new Vector4(origin.x / scale, origin.y / scale, 1f / Span, 1f));
        }

        void DirtyAll() { for (int i = 0; i < dirty.Length; i++) dirty[i] = true; changed = true; }
        void Upload()
        {
            int count = 0;
            foreach (bool tile in dirty) if (tile) count++;
            if (field && count <= 32)
            {
                for (int tile = 0; tile < dirty.Length; tile++)
                {
                    if (!dirty[tile]) continue;
                    int x0 = tile % Tiles * Tile, y0 = tile / Tiles * Tile;
                    for (int y = 0; y < Tile; y++) System.Array.Copy(pixels, (y0 + y) * Size + x0, tilePixels, y * Tile, Tile);
                    staging.SetPixelData(tilePixels, 0); staging.Apply(false, false);
                    Graphics.CopyTexture(staging, 0, 0, 0, 0, Tile, Tile, field, 0, 0, x0, y0);
                    dirty[tile] = false;
                }
            }
            else
            {
                // One full R8 upload is cheaper than hundreds of staging/copy calls after a shift.
                if (!fallback) fallback = new Texture2D(Size, Size, TextureFormat.R8, false, true)
                    { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                fallback.SetPixelData(pixels, 0); fallback.Apply(false, false);
                if (field) Graphics.CopyTexture(fallback, 0, 0, field, 0, 0);
                System.Array.Clear(dirty, 0, dirty.Length);
            }
        }

        void Observe(Transform actor)
        {
            if (!seen.Add(actor)) return;
            Vector3 p = actor.position;
            if (!tracks.TryGetValue(actor, out var track)) { tracks.Add(actor, new Track { last = p }); return; }
            Vector3 delta = p - track.last; track.last = p; delta.y = 0;
            float length = delta.magnitude;
            if (length > 3f) { track.distance = 0; tracks[actor] = track; return; }
            if (length < .025f) { tracks[actor] = track; return; }
            Vector3 forward = delta / length;
            float nextStep = StepLength - track.distance;
            while (nextStep <= length)
            {
                Vector3 point = p - forward * (length - nextStep);
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                point += right * (track.left ? -.105f : .105f); track.left = !track.left;
                Stamp(point, forward, right); nextStep += StepLength;
            }
            track.distance = Mathf.Repeat(track.distance + length, StepLength);
            tracks[actor] = track;
        }

        void Stamp(Vector3 p, Vector3 forward, Vector3 right)
        {
            if (!Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out var hit, 1.3f, ~0, QueryTriggerInteraction.Ignore) ||
                !(hit.collider is TerrainCollider) || hit.normal.y < .55f) return;
            float scale = Size / Span;
            Vector2 center = new Vector2(hit.point.x * scale - origin.x, hit.point.z * scale - origin.y);
            int cx = Mathf.FloorToInt(center.x), cy = Mathf.FloorToInt(center.y);
            for (int y = Mathf.Max(0, cy - 3); y <= Mathf.Min(Size - 1, cy + 3); y++)
            for (int x = Mathf.Max(0, cx - 3); x <= Mathf.Min(Size - 1, cx + 3); x++)
            {
                Vector3 offset = new Vector3(x + .5f - center.x, 0, y + .5f - center.y) / scale;
                float u = Vector3.Dot(offset, right) / .075f, v = Vector3.Dot(offset, forward) / .16f;
                byte value = (byte)Mathf.RoundToInt(255 * (1 - Mathf.SmoothStep(0, 1, u * u + v * v)));
                int i = y * Size + x;
                if (value <= pixels[i]) continue;
                pixels[i] = value;
                int tile = y / Tile * Tiles + x / Tile;
                active[tile] = dirty[tile] = true; changed = true;
            }
        }

        void OnDisable() { initialized = false; if (instance == this) Shader.SetGlobalVector(Region, Vector4.zero); }
        void OnDestroy()
        {
            if (instance != this) return;
            Shader.SetGlobalVector(Region, Vector4.zero); Shader.SetGlobalTexture(Mask, Texture2D.blackTexture);
            if (field) { field.Release(); Destroy(field); }
            if (staging) Destroy(staging);
            if (fallback) Destroy(fallback);
            if (instance == this) instance = null;
        }
    }
}
