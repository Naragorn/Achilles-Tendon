using System.Collections.Generic;
using AchillesTendon.Logic;
using ThunderRoad;
using UnityEngine;

namespace AchillesTendon
{
    /// <summary>
    /// Runtime debug drawing. Unity gizmos do not render in a built game, so the
    /// heel zones and hit markers are plain sphere meshes without colliders.
    /// </summary>
    internal sealed class DebugVisualizer
    {
        private const float HitMarkerDiameter = 0.03f;

        // Shader candidates, first found wins. Which ones exist in the game build
        // could not be verified offline; the chosen one is logged once.
        private static readonly string[] ShaderCandidates =
        {
            "Sprites/Default",
            "Universal Render Pipeline/Unlit",
            "Unlit/Color",
        };

        private static readonly Color ZoneColor = new Color(1f, 0.85f, 0f, 0.35f);
        private static readonly Color HeelHitColor = new Color(0f, 1f, 0f, 0.9f);
        private static readonly Color MissColor = new Color(1f, 0f, 0f, 0.9f);

        private readonly Dictionary<Creature, GameObject[]> zoneMarkers = new Dictionary<Creature, GameObject[]>();
        private readonly List<KeyValuePair<GameObject, float>> hitMarkers = new List<KeyValuePair<GameObject, float>>();
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private readonly List<Creature> staleCreatures = new List<Creature>();

        private Shader shader;
        private bool shaderResolved;

        // Debug Logging only: what the markers do when their options change, and how far each heel zone sphere
        // sits from its heel in the frame that is drawn (ZONE LAG, for a few seconds after Show Heel Zones is
        // turned on). Evidence for the rule that nothing is shown mispositioned or after it was turned off.
        private const float ZoneLagLogSeconds = 4f;
        private const float StaleMarkerLogInterval = 0.5f;
        private bool? lastShowHitMarkers;
        private bool? lastShowHeelZones;
        private float nextStaleMarkerLog;
        private float zoneLagLogUntil = float.NegativeInfinity;
        private int lastZoneLagFrame = -1;

        public DebugVisualizer()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            Camera.onPreRender += OnPreRender;
        }

        /// <summary>
        /// Runs in ScriptLateUpdate: after the animator moved the feet of NPCs without physics (a sphere placed in
        /// ScriptUpdate sat where the heel was one frame before, ZONE LAG), and after the Mod Menu applied a changed
        /// option this frame, so a sphere turned off is gone in the frame the toggle changes.
        /// </summary>
        public void LateUpdate()
        {
            LogOptionChanges();
            RemoveHiddenHitMarkers();
            LogStaleMarkers();
            ExpireHitMarkers();
            UpdateZones();
        }

        // Debug Logging only: a marker still shown while Show Hit Markers is off would be the stale state this
        // class must never draw (the probe counts these lines).
        private void LogStaleMarkers()
        {
            if (!ModOptions.ShowHitMarkers && hitMarkers.Count > 0 && Time.time >= nextStaleMarkerLog)
            {
                nextStaleMarkerLog = Time.time + StaleMarkerLogInterval;
                ModLog.Verbose("HIT MARKERS | " + hitMarkers.Count + " still shown with Show Hit Markers off");
            }
        }

        public void AddHitMarker(Vector3 position, bool isHeelHit)
        {
            if (!DebugMarkerRules.HitMarkersVisible(ModOptions.ShowHitMarkers, ModOptions.TendonEnabled))
            {
                return;
            }
            var marker = CreateSphere("AchillesTendon.HitMarker", isHeelHit ? HeelHitColor : MissColor);
            marker.transform.position = position;
            marker.transform.localScale = Vector3.one * HitMarkerDiameter;
            hitMarkers.Add(new KeyValuePair<GameObject, float>(marker, Time.time + ModOptions.HitMarkerDuration));
            ModLog.Verbose("HIT MARKERS | 1 added | " + hitMarkers.Count + " shown");
        }

        private void LogOptionChanges()
        {
            var showHitMarkers = ModOptions.ShowHitMarkers;
            if (lastShowHitMarkers != showHitMarkers)
            {
                if (lastShowHitMarkers.HasValue)
                {
                    ModLog.Verbose("HIT MARKERS | Show Hit Markers " + (showHitMarkers ? "on" : "off") + " | " + hitMarkers.Count + " shown");
                }
                lastShowHitMarkers = showHitMarkers;
            }
            var showHeelZones = ModOptions.ShowHeelZones;
            if (lastShowHeelZones != showHeelZones)
            {
                if (showHeelZones)
                {
                    zoneLagLogUntil = Time.time + ZoneLagLogSeconds;
                }
                lastShowHeelZones = showHeelZones;
            }
        }

        private void OnBeginCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            LogZoneLag();
        }

        private void OnPreRender(Camera camera)
        {
            LogZoneLag();
        }

        // Runs just before a camera draws, after every update of the frame: the distance between each heel zone
        // sphere and the zone centre computed from where the foot is now is what the eye sees as lag.
        private void LogZoneLag()
        {
            try
            {
                if (!ModOptions.DebugLogging || zoneMarkers.Count == 0 || Time.time > zoneLagLogUntil || Time.frameCount == lastZoneLagFrame)
                {
                    return;
                }
                lastZoneLagFrame = Time.frameCount;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var settings = ModOptions.CurrentHeelHitSettings();
                foreach (var pair in zoneMarkers)
                {
                    var creature = pair.Key;
                    if (creature == null)
                    {
                        continue;
                    }
                    ModLog.Info("ZONE LAG | " + GameAdapters.Label(creature) + " | f=" + Time.frameCount + " | ragdoll=" + creature.ragdoll.state
                        + " | left=" + (Lag(pair.Value[0], creature, LegSide.Left, settings) * 100f).ToString("0.00", ci) + " cm"
                        + " right=" + (Lag(pair.Value[1], creature, LegSide.Right, settings) * 100f).ToString("0.00", ci) + " cm");
                }
            }
            catch (System.Exception ex)
            {
                ModLog.Error("Zone lag check failed: " + ex);
                zoneLagLogUntil = float.NegativeInfinity;
            }
        }

        private static float Lag(GameObject marker, Creature creature, LegSide side, HeelHitSettings settings)
        {
            var foot = GameAdapters.FootOf(creature, side);
            if (marker == null || foot == null || !marker.activeSelf)
            {
                return float.NaN;
            }
            var center = HeelZone.Center(
                GameAdapters.ToVec3(foot.transform.position),
                GameAdapters.ToVec3(creature.transform.forward),
                settings.ZoneBackOffset,
                settings.ZoneHeightOffset);
            return Vector3.Distance(marker.transform.position, GameAdapters.ToVector3(center));
        }

        public void Clear()
        {
            foreach (var markers in zoneMarkers.Values)
            {
                DestroyAll(markers);
            }
            zoneMarkers.Clear();
            foreach (var entry in hitMarkers)
            {
                Destroy(entry.Key);
            }
            hitMarkers.Clear();
        }

        // Show Hit Markers (or the mod) off: every marker goes at once, not when its Hit Marker Duration runs out.
        private void RemoveHiddenHitMarkers()
        {
            if (hitMarkers.Count == 0 || DebugMarkerRules.HitMarkersVisible(ModOptions.ShowHitMarkers, ModOptions.TendonEnabled))
            {
                return;
            }
            var removed = hitMarkers.Count;
            foreach (var entry in hitMarkers)
            {
                Destroy(entry.Key);
            }
            hitMarkers.Clear();
            ModLog.Verbose("HIT MARKERS | " + removed + " removed | " + (ModOptions.ShowHitMarkers ? "Achilles Tendon" : "Show Hit Markers") + " off");
        }

        private void UpdateZones()
        {
            if (!DebugMarkerRules.ZonesVisible(ModOptions.ShowHeelZones, ModOptions.TendonEnabled))
            {
                if (zoneMarkers.Count > 0)
                {
                    foreach (var markers in zoneMarkers.Values)
                    {
                        DestroyAll(markers);
                    }
                    zoneMarkers.Clear();
                }
                return;
            }

            var settings = ModOptions.CurrentHeelHitSettings();
            foreach (var creature in Creature.allActive)
            {
                if (creature == null || creature.isKilled || creature.isPlayer)
                {
                    continue;
                }
                if (!zoneMarkers.TryGetValue(creature, out var markers))
                {
                    markers = new[]
                    {
                        CreateSphere("AchillesTendon.HeelZone.Left", ZoneColor),
                        CreateSphere("AchillesTendon.HeelZone.Right", ZoneColor),
                    };
                    zoneMarkers[creature] = markers;
                }
                PlaceZone(markers[0], creature, LegSide.Left, settings);
                PlaceZone(markers[1], creature, LegSide.Right, settings);
            }

            staleCreatures.Clear();
            foreach (var pair in zoneMarkers)
            {
                var creature = pair.Key;
                if (creature == null
                    || creature.isKilled
                    || creature.isPlayer
                    || !Creature.allActive.Contains(creature))
                {
                    staleCreatures.Add(creature);
                }
            }
            foreach (var creature in staleCreatures)
            {
                DestroyAll(zoneMarkers[creature]);
                zoneMarkers.Remove(creature);
            }
        }

        private static void PlaceZone(GameObject marker, Creature creature, LegSide side, HeelHitSettings settings)
        {
            var foot = GameAdapters.FootOf(creature, side);
            if (foot == null)
            {
                marker.SetActive(false);
                return;
            }
            var center = HeelZone.Center(
                GameAdapters.ToVec3(foot.transform.position),
                GameAdapters.ToVec3(creature.transform.forward),
                settings.ZoneBackOffset,
                settings.ZoneHeightOffset);
            marker.SetActive(true);
            marker.transform.position = GameAdapters.ToVector3(center);
            marker.transform.localScale = Vector3.one * (settings.ZoneRadius * 2f);
        }

        private void ExpireHitMarkers()
        {
            var now = Time.time;
            for (var i = hitMarkers.Count - 1; i >= 0; i--)
            {
                if (hitMarkers[i].Value <= now)
                {
                    Destroy(hitMarkers[i].Key);
                    hitMarkers.RemoveAt(i);
                    ModLog.Verbose("HIT MARKERS | 1 expired | " + hitMarkers.Count + " shown");
                }
            }
        }

        private GameObject CreateSphere(string name, Color color)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            // Hit markers are made inside the game's contact callback (onCreatureHit runs in
            // CollisionHandler.OnCollisionEnter), where Unity refuses DestroyImmediate and the
            // collider stayed: weapons bumped into the marker (Windows run 2026-11-23, 113x
            // "Target physics material not found [/AchillesTendon.HitMarker]"). Disabled at once,
            // so it never takes part in a physics step, and removed at the end of the frame.
            var collider = sphere.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            var material = MaterialFor(color);
            if (material != null)
            {
                sphere.GetComponent<Renderer>().sharedMaterial = material;
            }
            return sphere;
        }

        private Material MaterialFor(Color color)
        {
            if (materials.TryGetValue(color, out var material))
            {
                return material;
            }
            var found = ResolveShader();
            if (found == null)
            {
                return null;
            }
            material = new Material(found);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            materials[color] = material;
            return material;
        }

        private Shader ResolveShader()
        {
            if (shaderResolved)
            {
                return shader;
            }
            shaderResolved = true;
            foreach (var candidate in ShaderCandidates)
            {
                shader = Shader.Find(candidate);
                if (shader != null)
                {
                    ModLog.Info("Debug markers use shader: " + candidate);
                    return shader;
                }
            }
            ModLog.Warn("No debug shader found (" + string.Join(", ", ShaderCandidates) + "); markers keep Unity's default material.");
            return null;
        }

        private static void DestroyAll(GameObject[] objects)
        {
            foreach (var obj in objects)
            {
                Destroy(obj);
            }
        }

        private static void Destroy(GameObject obj)
        {
            if (obj != null)
            {
                Object.Destroy(obj);
            }
        }
    }
}
