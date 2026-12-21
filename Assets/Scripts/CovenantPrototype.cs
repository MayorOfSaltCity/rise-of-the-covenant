using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Covenant
{
    // A small, original greybox demonstrating mechanics; not the narrative game world.
    public sealed class CovenantPrototype : MonoBehaviour
    {
        private readonly List<CovenantNpc> npcs = new List<CovenantNpc>();
        private readonly List<HostileController> hostiles = new List<HostileController>();
        private IrenController player;
        private GroundMount mount;
        private Camera view;
        private GameObject ledger;
        private bool hasEvidence;
        private CovenantNpc talking;
        private int publicDisturbance;
        private float nextStrike;
        private float lastDisturbance = -10f;
        private string notice = "Explore the settlement; find the missing ledger in the cave.";

        private bool InSettlement => player.transform.position.z < 0f;

        private void Start()
        {
            Material ground = Material(Color.gray);
            Box("World ground", new Vector3(0,-0.5f,0), new Vector3(76,1,76), ground);
            Material road = Material(new Color(0.5f,0.4f,0.25f));
            Box("Road", new Vector3(0,0.015f,0), new Vector3(4,0.03f,72), road);
            Material stone = Material(new Color(0.38f,0.34f,0.29f));
            Box("Record hall", new Vector3(-9,2,-16), new Vector3(7,4,7), stone);
            Box("Workshop", new Vector3(9,2,-16), new Vector3(6,4,7), stone);
            Box("Settlement wall west", new Vector3(-16,1.5f,-4), new Vector3(25,3,1), stone);
            Box("Settlement wall east", new Vector3(16,1.5f,-4), new Vector3(25,3,1), stone);

            // An explicit cave traversal route with increasingly elevated ledges.
            Box("Cave left wall", new Vector3(12,3,24), new Vector3(1,6,18), stone);
            Box("Cave right wall", new Vector3(22,3,24), new Vector3(1,6,18), stone);
            Box("Cave back", new Vector3(17,3,33), new Vector3(10,6,1), stone);
            Box("Cave ledge A", new Vector3(17,0.5f,19), new Vector3(4,1,3), stone);
            Box("Cave ledge B", new Vector3(17,1f,23.5f), new Vector3(4,2,3), stone);
            Box("Cave ledge C", new Vector3(17,1.5f,28), new Vector3(4,3,3), stone);
            ledger = Box("Missing ration ledger", new Vector3(17,3.25f,28),
                new Vector3(0.5f,0.5f,0.5f), Material(Color.yellow));
            ledger.GetComponent<Collider>().enabled = false;

            GameObject cameraObject = new GameObject("Exploration camera");
            view = cameraObject.AddComponent<Camera>(); view.tag = "MainCamera";
            cameraObject.AddComponent<AudioListener>();
            view.fieldOfView = 65f;
            GameObject sun = new GameObject("Sun");
            Light light = sun.AddComponent<Light>(); light.type = LightType.Directional;
            light.intensity = 1.2f; sun.transform.rotation = Quaternion.Euler(50,-30,0);
            RenderSettings.ambientLight = new Color(0.50f,0.50f,0.50f);

            GameObject iren = Character("Iren", new Vector3(0,0.15f,-25), new Color(0.16f,0.4f,0.8f));
            player = iren.AddComponent<IrenController>(); player.Setup(view);
            GameObject horse = new GameObject("Ground mount");
            horse.transform.position = new Vector3(-3,0,-24);
            Visual(horse.transform, PrimitiveType.Cube, new Vector3(0,0.75f,0),
                new Vector3(0.9f,1.15f,2f), Material(new Color(0.45f,0.25f,0.12f)));
            mount = horse.AddComponent<GroundMount>();
            CreateNpc("Mara", "The ration records must be public, even if the council falls.",
                true, new Vector3(-4,0.05f,-19), new Vector3(-3,0,0));
            CreateNpc("Tovan", "Protect the witnesses first. They have families.",
                false, new Vector3(4,0.05f,-21), new Vector3(3,0,0));
            CreateHostile("Street thug", new Vector3(5,0.05f,-9), 7);
            CreateHostile("Road bandit", new Vector3(-5,0.05f,10), 9);
            CreateHostile("Wild beast", new Vector3(-13,0.05f,22), 11);
            FollowCamera();
        }

        private void Update()
        {
            if (player == null) return;
            if (player.Health <= 0)
            {
                if (PrototypeInput.Key(KeyCode.R, true))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }
            if (talking != null && Vector3.Distance(talking.transform.position, player.transform.position) > 4f)
                talking = null;
            player.Step();
            foreach (CovenantNpc npc in npcs) npc.Patrol(npc == talking);
            if (PrototypeInput.Key(KeyCode.M, true))
                notice = player.ToggleMount(mount) ? (player.Mounted != null ? "Mounted." : "Dismounted.") :
                    "Stand on level ground near the mount, with space to dismount.";
            if (PrototypeInput.Key(KeyCode.E, true)) Interact();
            if (talking != null)
            {
                if (PrototypeInput.Key(KeyCode.Alpha1, true)) Decide(true);
                if (PrototypeInput.Key(KeyCode.Alpha2, true)) Decide(false);
            }
            if (PrototypeInput.Key(KeyCode.F, true)) Strike();
            foreach (HostileController enemy in hostiles)
                if (enemy.Step(player)) RegisterCombat();
            if (player.transform.position.y < -8) player.Hurt(100);
        }

        private void LateUpdate() { if (player != null) FollowCamera(); }

        private void FollowCamera()
        {
            Vector3 target = player.transform.position + Vector3.up * 1.2f;
            Vector3 offset = new Vector3(0,5,-7);
            if (Physics.SphereCast(target, 0.2f, offset.normalized, out RaycastHit hit, offset.magnitude))
                offset = offset.normalized * Mathf.Max(0.8f, hit.distance - 0.2f);
            view.transform.position = target + offset;
            view.transform.LookAt(target);
        }

        private void Interact()
        {
            if (talking != null) { talking = null; return; }
            if (!hasEvidence && player.Grounded && player.Mounted == null && player.transform.position.y >= 2.8f &&
                Vector3.Distance(player.transform.position + Vector3.up,
                    ledger.transform.position) < 1.8f)
            {
                hasEvidence = true; ledger.SetActive(false);
                notice = "Ledger found. Return to Mara or Tovan."; return;
            }
            float closest = 3f;
            foreach (CovenantNpc npc in npcs)
            {
                float distance = Vector3.Distance(npc.transform.position, player.transform.position);
                if (distance < closest) { closest = distance; talking = npc; }
            }
            notice = talking == null ? "Nothing nearby to investigate." : talking.Name + ": " + talking.Speak(hasEvidence);
        }

        private void Decide(bool disclose)
        {
            if (!talking.Choose(disclose, hasEvidence)) return;
            notice = talking.Name + ": " + talking.Memory;
        }

        private void Strike()
        {
            if (Time.time < nextStrike) return;
            nextStrike = Time.time + 0.45f;
            HostileController target = null;
            float closest = 2.4f;
            Vector3 from = player.transform.position + Vector3.up;
            foreach (HostileController enemy in hostiles)
            {
                if (!enemy.Alive) continue;
                Vector3 delta = enemy.transform.position + Vector3.up - from;
                if (delta.magnitude > closest || Vector3.Angle(player.transform.forward, delta) > 70f) continue;
                if (Physics.Raycast(from, delta.normalized, out RaycastHit hit, delta.magnitude + 0.1f) &&
                    hit.collider.GetComponentInParent<HostileController>() != enemy) continue;
                closest = delta.magnitude; target = enemy;
            }
            if (target == null) { notice = "No hostile in reach. Face the target."; return; }
            target.Hurt(20); RegisterCombat();
            notice = target.Alive ? target.name + " wounded." : target.name + " defeated.";
        }

        private void RegisterCombat()
        {
            // One combat system everywhere; public violence has a local social consequence.
            if (InSettlement && Time.time - lastDisturbance >= 3f)
            {
                publicDisturbance++; lastDisturbance = Time.time;
            }
        }

        private void OnGUI()
        {
            if (player == null) return;
            GUILayout.BeginArea(new Rect(12,12, Mathf.Min(Screen.width - 24,620), 330), GUI.skin.box);
            GUILayout.Label("Rise of the Covenant — mechanics greybox");
            GUILayout.Label("Health: " + player.Health + " | Area: " + (InSettlement ? "Settlement" : "Wilderness") +
                " | Public disturbances: " + publicDisturbance);
            GUILayout.Label("WASD move • Shift run • Space jump (on foot) • E interact • M mount • F strike");
            GUILayout.Label("Ledger: " + (hasEvidence ? "Recovered" : "Missing"));
            GUILayout.Label(notice);
            if (talking != null)
            {
                GUILayout.Label(talking.Name + " — trust " + talking.Trust);
                GUILayout.Label(talking.Speak(hasEvidence));
                if (hasEvidence && !talking.HasChosen)
                    GUILayout.Label("1 — Share the evidence | 2 — Protect the witnesses");
            }
            if (player.Health <= 0) GUILayout.Label("Defeated. Press R to restart.");
            GUILayout.EndArea();
        }

        private void CreateNpc(string name, string belief, bool disclosure, Vector3 position, Vector3 patrol)
        {
            GameObject obj = Character(name, position, new Color(0.2f,0.7f,0.4f));
            CovenantNpc npc = obj.AddComponent<CovenantNpc>(); npc.Setup(name, belief, disclosure, patrol);
            npcs.Add(npc);
        }

        private void CreateHostile(string name, Vector3 position, int damage)
        {
            GameObject obj = Character(name, position, new Color(0.8f,0.22f,0.14f));
            HostileController enemy = obj.AddComponent<HostileController>();
            enemy.Damage = damage; enemy.Setup(); hostiles.Add(enemy);
        }

        private static GameObject Character(string name, Vector3 position, Color color)
        {
            GameObject root = new GameObject(name); root.transform.position = position;
            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0,0.9f,0);
            cc.stepOffset = 0.25f;
            Visual(root.transform, PrimitiveType.Capsule, new Vector3(0,0.9f,0),
                new Vector3(0.7f,0.9f,0.7f), Material(color));
            return root;
        }

        private static GameObject Box(string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name; obj.transform.position = position; obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        private static void Visual(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position; obj.transform.localScale = scale;
            obj.GetComponent<Collider>().enabled = false;
            obj.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material Material(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
                shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            Material material = new Material(shader); material.color = color;
            return material;
        }
    }
}
