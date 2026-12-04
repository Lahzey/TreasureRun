using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TreasureRun.Ascensions;
using TreasureRun.Ascensions.Phase3;
using TreasureRun.Audio;
using TreasureRun.Balance;
using TreasureRun.Core;
using TreasureRun.Treasures;
using TreasureRun.Voxels;
using UnityEngine;

namespace TreasureRun.Pois
{
    /// <summary>
    /// Blood Ritual (docs/poi-plan.md §10): an old ritual circle on a random 3x3 of its section. Four rites, in order:
    /// infuse it with mana (a slider sets how fast, up to 30 a second), offer gold, sacrifice a treasure, then land
    /// killing blows with the tower built in its centre (any tower, swapped at will). Each rite lights one of its four
    /// pillars. Then spikes of frozen blood burst out of the ground and entomb the tower, and the whole circle becomes one
    /// tower (<see cref="BloodWeapon"/>) whose attack echoes the entombed kind's, with fixed damage by wave.
    /// </summary>
    public sealed class BloodRitual : PoiSite
    {
        public const string ModelCircle = "pois/blood_ritual/circle", ModelSeal = "pois/blood_ritual/seal";
        public const string SoundInfuse = "pois/blood_ritual/infuse", SoundOffering = "pois/blood_ritual/offering",
                            SoundSacrifice = "pois/blood_ritual/sacrifice", SoundDrop = "pois/blood_ritual/blood_drop",
                            SoundRite = "pois/blood_ritual/rite", SoundSeal = "pois/blood_ritual/seal_open", SoundEntomb = "pois/blood_ritual/entomb";

        public static readonly List<BloodRitual> All = new List<BloodRitual>();

        /// <summary>
        /// The pillars, one per rite, lit from the smallest to the largest (corner offsets in cells, model height in
        /// voxels): the mana's at the near corner (low, so it hides little of the centre), the gold's and the sacrifice's
        /// at the sides, the kills' at the far corner (tallest). The camera looks along world (+x, -z).
        /// </summary>
        private static readonly (int dx, int dz, int height)[] Pillars = { (-1, 1, 7), (-1, -1, 11), (1, 1, 11), (1, -1, 14) };

        /// <summary>Dev console: the next Blood Ritual placed is completed at once by this (then forgotten).</summary>
        public static System.Action<BloodRitual> DevOnPlaced;

        private static readonly HarmonyLib.AccessTools.FieldRef<Enemy, int> bleedStacks = HarmonyLib.AccessTools.FieldRefAccess<Enemy, int>("bleed");

        public static PoiDef Create() => new PoiDef
        {
            Id = BloodRitualLogic.Id,
            Name = "Blood Ritual",
            Icon = "poi/blood_ritual",
            MinWave = BloodRitualLogic.MinWave,
            Description = $"An old circle of blood magic. Complete its four rites ({BloodRitualLogic.ManaNeeded} mana, {BloodRitualLogic.GoldNeeded} gold, " +
                          $"a treasure, {BloodRitualLogic.KillsNeeded} killing blows by the tower in its centre) and that tower is entombed in frozen blood: " +
                          "the circle becomes one great tower with an attack of its own.",
            IsAvailable = run => GameHelpers.Level <= BloodRitualLogic.LastOmenWave,
            Style = () => new BloodRitualStyle(),
            Attach = go => go.AddComponent<BloodRitual>(),
        };

        // ------------------------------------------------------------------ state (Record)

        public int Mana => Mathf.RoundToInt(Record.Get("mana"));
        public bool GoldPaid => Record.Get("gold") > 0f;
        public bool Sacrificed => Record.Get("sacrifice") > 0f;
        public int Kills => Mathf.RoundToInt(Record.Get("kills"));
        public RitualStep Step => BloodRitualLogic.StepOf(Mana, GoldPaid, Sacrificed, Kills);
        public bool Complete => Record.Get("attack") > 0f;
        public BloodAttack Attack => (BloodAttack)Mathf.Max(0, Mathf.RoundToInt(Record.Get("attack")) - 1);
        /// <summary>The treasure given up (its name), or null.</summary>
        public string SacrificedName => Record.Items.Count > 0 ? (TreasureRegistry.Get(Record.Items[0])?.Name ?? Record.Items[0]) : null;

        /// <summary>Mana per second set with the slider (0 = off).</summary>
        public int Rate
        {
            get => Mathf.Clamp(Mathf.RoundToInt(Record.Get("rate")), 0, BloodRitualLogic.MaxManaPerSecond);
            set => Record.Set("rate", Mathf.Clamp(value, 0, BloodRitualLogic.MaxManaPerSecond));
        }

        /// <summary>The centre cell's floor (where the tower stands).</summary>
        public Vector3 Slot => slot;
        public Vector2Int Grid => new Vector2Int(Mathf.RoundToInt(slot.x), Mathf.RoundToInt(slot.z));
        /// <summary>The tower standing in the centre (during the last rite), or null.</summary>
        public Tower CentreTower => centreTower;
        /// <summary>Is the centre cell open for building (the last rite, nothing there yet)?</summary>
        public bool CentreOpen => sealOpen && !Complete && !entombing && centreTower == null && centreOther == null;
        /// <summary>The top of the frozen spikes (the entombed tower's attacks come from there).</summary>
        public Vector3 Crown => slot + Vector3.up * (towerHeight + 0.7f);
        public float TowerHeight => towerHeight;
        public bool Entombing => entombing;
        public BloodWeapon Weapon => weapon;
        /// <summary>Is the pillar of this rite (0-3, smallest to largest) lit?</summary>
        public bool PillarLit(int i) => pillarLit[i];
        /// <summary>A rite's pillar height in voxels.</summary>
        public static int PillarHeight(int i) => Pillars[i].height;
        /// <summary>Where a rite's pillar holds its flame (0-3, smallest to largest): the entombed tower's attacks may come from there.</summary>
        public Vector3 PillarFlame(int i) => PillarTop(i);

        public override string Status
        {
            get
            {
                string s = $"centre {Grid.x},{Grid.y}: {Step}, mana {Mana}/{BloodRitualLogic.ManaNeeded} at {Rate}/s, gold {(GoldPaid ? "paid" : "-")}, " +
                           $"sacrifice {SacrificedName ?? "-"}, kills {Kills}/{BloodRitualLogic.KillsNeeded}";
                if (centreTower != null) s += $", centre tower {centreTower.towerType}";
                if (Complete) s += $", entombed: {BloodRitualLogic.Def(Attack).Name}, hits {Record.Get("hits"):0}, damage {Record.Get("damage"):0}, slain {Record.Get("slain"):0}";
                return s;
            }
        }

        private Vector3 slot;
        private GameObject structure, centreBox;
        private Transform seal, fx;
        private readonly GameObject[] pillarModels = new GameObject[4];
        private readonly MeshRenderer[] flames = new MeshRenderer[4];
        private readonly bool[] pillarLit = new bool[4];
        private PoiPopup popup;
        private RitualStep popupStep = (RitualStep)(-1);
        private float owed, refreshTimer, scanTimer, infuseShown, flash, towerHeight = 1f;
        private bool powered = true, sealOpen, entombing;
        private Tower centreTower;
        private GameObject centreOther;
        private BloodWeapon weapon;
        private SoundLoop infuseLoop;
        private ParticleSystem manaMotes, embers;
        private GameObject channel, glyph;
        private Material channelMat, glyphMat;
        private MeshRenderer heart;
        private LineRenderer reach;

        // ------------------------------------------------------------------ queries for the kill credit

        /// <summary>Is any ritual counting the killing blows of a tower in its centre?</summary>
        public static bool Watching
        {
            get
            {
                foreach (BloodRitual r in All)
                    if (r != null && r.centreTower != null && r.Step == RitualStep.Kills) return true;
                return false;
            }
        }

        public static bool IsCentreTower(Tower t)
        {
            if (t == null) return false;
            foreach (BloodRitual r in All) if (r != null && r.centreTower == t) return true;
            return false;
        }

        /// <summary>A ritual's centre tower of this type near a point (a projectile fired outside Tower.Fire).</summary>
        public static Tower CentreTowerNear(Vector3 p, TowerType type)
        {
            foreach (BloodRitual r in All)
            {
                Tower t = r != null ? r.centreTower : null;
                if (t == null || t.towerType != type) continue;
                Vector3 d = p - t.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude < 2.25f) return t;
            }
            return null;
        }

        /// <summary>The ritual whose open centre a ray aims at past the ritual's own boxes (the build ghost).</summary>
        public static BloodRitual CentreUnder(Ray ray, int mask)
        {
            if (All.Count == 0 || Mathf.Abs(ray.direction.y) < 1e-4f) return null;
            if (!Physics.Raycast(ray, out RaycastHit hit, 2000f, mask, QueryTriggerInteraction.Ignore)) return null;
            foreach (BloodRitual r in All)
            {
                if (r == null || !r.CentreOpen || hit.collider.gameObject != r.structure) continue;
                Vector3 p = ray.origin + ray.direction * ((r.slot.y - ray.origin.y) / ray.direction.y);
                if (Mathf.Abs(p.x - r.slot.x) < 0.45f && Mathf.Abs(p.z - r.slot.z) < 0.45f) return r;
            }
            return null;
        }

        // ------------------------------------------------------------------ placement

        protected override void OnPlaced()
        {
            All.Add(this);
            var (cx, cz) = BloodRitualStyle.CentreOf(Layout);
            slot = CellWorld(cx, cz, Layout.Height[cx, cz]);
            BuildStructure();
            BuildFx();
            for (int i = 0; i < 4; i++) SetPillar(i, RiteDone(i), false);
            if (Step >= RitualStep.Kills) OpenSeal(true);
            Core.Combat.EnemyKilled += OnKilled;
            if (DevOnPlaced != null)
            {
                System.Action<BloodRitual> dev = DevOnPlaced;
                DevOnPlaced = null;
                dev(this);
            }
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Core.Combat.EnemyKilled -= OnKilled;
            if (SacrificeUI.Current == this) SacrificeUI.Close();
        }

        private bool RiteDone(int i) => (int)Step > i;

        /// <summary>
        /// The model, the pillars and the seal; solid boxes over the eight cells round the centre (Building layer: they
        /// block building, a click opens the popup); a box over the centre until its seal opens (and again once it holds
        /// the entombed tower). All world-aligned, so the tall pillar stands at the far corner whatever the tile's rotation.
        /// </summary>
        private void BuildStructure()
        {
            int building = LayerMask.NameToLayer("Building");
            int layer = building >= 0 ? building : PoiPopup.ClickableLayer();
            structure = new GameObject("TR_BloodRitual") { layer = layer };
            structure.transform.SetParent(transform, false);
            structure.transform.position = slot;
            structure.transform.rotation = Quaternion.identity;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    var box = structure.AddComponent<BoxCollider>();
                    box.center = new Vector3(dx, 0.6f, dz);
                    box.size = new Vector3(1f, 1.2f, 1f);
                }
            PoiPopup.AddClick(structure, OpenPopup);
            centreBox = new GameObject("TR_RitualCentre") { layer = layer };
            centreBox.transform.SetParent(structure.transform, false);
            var cbox = centreBox.AddComponent<BoxCollider>();
            cbox.center = new Vector3(0f, 0.3f, 0f);
            cbox.size = new Vector3(1f, 0.6f, 1f);
            PoiPopup.AddClick(centreBox, OpenPopup);
            popup = new PoiPopup
            {
                Title = () => Complete ? BloodRitualLogic.Def(Attack).Name : Def.Name,
                Text = InfoText,
                ActionLabel = ActionLabel,
                SliderMin = 0, SliderMax = BloodRitualLogic.MaxManaPerSecond,
                SliderValue = () => Rate,
                Anchor = () => slot + Vector3.up * 2.2f,
            };

            if (VoxelLibrary.Spawn(ModelCircle, slot, Quaternion.identity, structure.transform) == null)
            {
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(structure.transform, false);
                disc.transform.localPosition = Vector3.up * 0.05f;
                disc.transform.localScale = new Vector3(2.9f, 0.05f, 2.9f);
                disc.GetComponent<Renderer>().material.color = new Color(0.25f, 0.2f, 0.22f);
            }
            var sealGo = new GameObject("TR_RitualSeal");
            sealGo.transform.SetParent(structure.transform, false);
            seal = sealGo.transform;
            if (VoxelLibrary.Spawn(ModelSeal, slot, Quaternion.identity, seal) == null)
            {
                GameObject lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(lid.GetComponent<Collider>());
                lid.transform.SetParent(seal, false);
                lid.transform.localPosition = Vector3.up * 0.1f;
                lid.transform.localScale = new Vector3(1f, 0.05f, 1f);
            }
            for (int i = 0; i < 4; i++) SetPillar(i, false, false);
        }

        private static string PillarModel(int i, bool lit) => $"pois/blood_ritual/pillar_{Pillars[i].height}{(lit ? "_lit" : "")}";

        private Vector3 PillarBase(int i) => slot + new Vector3(Pillars[i].dx, 0f, Pillars[i].dz);
        private Vector3 PillarTop(int i) => PillarBase(i) + Vector3.up * (Pillars[i].height * 0.1f + 0.12f);

        private void SetPillar(int i, bool lit, bool burst)
        {
            if (structure == null) return;
            if (pillarModels[i] != null) Destroy(pillarModels[i]);
            pillarModels[i] = VoxelLibrary.Spawn(PillarModel(i, lit), PillarBase(i), Quaternion.identity, structure.transform);
            if (pillarModels[i] == null)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(structure.transform, false);
                p.transform.position = PillarBase(i) + Vector3.up * Pillars[i].height * 0.05f;
                p.transform.localScale = new Vector3(0.4f, Pillars[i].height * 0.1f, 0.4f);
                p.GetComponent<Renderer>().material.color = lit ? BloodFx.Blood : new Color(0.2f, 0.18f, 0.2f);
                pillarModels[i] = p;
            }
            pillarLit[i] = lit;
            if (flames[i] != null) flames[i].enabled = lit;
            if (!burst) return;
            Vector3 top = PillarTop(i);
            Bloom.Spawn(top, BloodFx.BloodLight, 1.6f, 0.45f);
            SoulFx.GlowBurst(top, BloodFx.Blood, 18, 1.8f, 0.16f, 0.7f, 0.6f);
            Phase1Bolts(PillarTop(i), slot + Vector3.up * 0.3f);
        }

        private static void Phase1Bolts(Vector3 from, Vector3 to)
        {
            for (int k = 0; k < 2; k++) Ascensions.Phase1.Phase1Kit.Bolt(from, to, BloodFx.BloodLight, 0.05f, 0.18f, 9);
        }

        // ------------------------------------------------------------------ popup

        private void OpenPopup()
        {
            RitualStep step = Step;
            popupStep = step;
            popup.SliderChanged = step == RitualStep.Mana ? SetRate : (System.Action<int>)null;
            popup.Action = step == RitualStep.Gold ? OfferGold : step == RitualStep.Sacrifice ? (System.Action)OpenSacrifice : null;
            popup.Show(slot);
        }

        /// <summary>Reopens the popup in the new step's form (slider, button or none) if it is open.</summary>
        private void RefreshPopup()
        {
            if (popup == null || !popup.IsOpen) return;
            if (Step != popupStep)
            {
                popup.Close();
                OpenPopup();
            }
            else popup.Refresh();
        }

        private string ActionLabel()
        {
            switch (Step)
            {
                case RitualStep.Gold: return $"Offer {BloodRitualLogic.GoldNeeded}g";
                case RitualStep.Sacrifice: return "Choose a treasure";
                default: return "";
            }
        }

        private string InfoText()
        {
            if (Complete)
            {
                BloodAttackDef d = BloodRitualLogic.Def(Attack);
                int wave = Mathf.Max(1, GameHelpers.Level);
                string kind = Record.Get("kind") > 0f ? TowerName((TowerType)(Mathf.RoundToInt(Record.Get("kind")) - 1)) : "tower";
                string second = d.Second != null
                    ? $"\nGreat strike: {Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(d.Second, wave), wave)} damage (x{d.Second.Health} health, x{d.Second.Armor} armor, x{d.Second.Shield} shield)"
                    : "";
                return $"The entombed {kind}. {d.Description}\n" +
                       $"Hit: {Waves.CustomWaves.Scaled(BloodRitualLogic.Damage(Attack, wave), wave)} damage (x{d.Health} health, x{d.Armor} armor, x{d.Shield} shield){second}\n" +
                       $"Every hit bleeds for {BloodRitualLogic.BleedShare:P0} of its damage.\n" +
                       $"Reach: {d.Range:0.#} tiles   Slain: {Record.Get("slain"):0}";
            }
            RitualStep step = Step;
            string Line(RitualStep s, string text, string progress)
            {
                if (step > s) return $"<color=#7a7a7a>{(int)s + 1}. {text}: done</color>";
                if (step == s) return $"<b><color=#ff6060>{(int)s + 1}. {text}</color></b>{progress}";
                return $"<color=#9a9a9a>{(int)s + 1}. {text}</color>";
            }
            string mana = step == RitualStep.Mana
                ? $": {Mana}/{BloodRitualLogic.ManaNeeded} ({(Rate == 0 ? "set the mana below" : powered ? $"{Rate}/s" : $"{Rate}/s, waiting for mana")})" : "";
            string gold = step == RitualStep.Gold && GameHelpers.Gold < BloodRitualLogic.GoldNeeded ? $" (you have {GameHelpers.Gold})" : "";
            string kills = step == RitualStep.Kills ? $": {Kills}/{BloodRitualLogic.KillsNeeded}" : "";
            string text = "Complete the rites and the tower in its centre is entombed: the circle becomes one great tower.\n" +
                          Line(RitualStep.Mana, $"Infuse {BloodRitualLogic.ManaNeeded} mana", mana) + "\n" +
                          Line(RitualStep.Gold, $"Offer {BloodRitualLogic.GoldNeeded} gold", gold) + "\n" +
                          Line(RitualStep.Sacrifice, "Sacrifice a treasure", "") + "\n" +
                          Line(RitualStep.Kills, $"{BloodRitualLogic.KillsNeeded} killing blows from its centre", kills);
            if (step == RitualStep.Kills)
            {
                if (centreTower != null) text += $"\nIn the centre: {TowerName(centreTower.towerType)}" +
                                                 (centreTower.towerType == TowerType.Lookout ? " (it lands no killing blows)" : "");
                else if (centreOther != null) text += "\nA building in the centre lands no killing blows.";
                else text += "\nBuild any tower in the centre (it can be swapped).";
            }
            return text;
        }

        private static string TowerName(TowerType t)
        {
            AscensionTarget? a = AscensionTargets.FromTowerType(t);
            return a.HasValue ? AscensionTargets.DisplayName(a.Value) : t.ToString();
        }

        // ------------------------------------------------------------------ the rites

        public void SetRate(int rate)
        {
            int before = Rate;
            Rate = rate;
            if (before == 0 && Rate > 0) SoundLibrary.Play(SoundDrop, slot + Vector3.up * 0.4f, 0.8f);
        }

        /// <summary>The second rite: the gold, if there is enough.</summary>
        public void OfferGold()
        {
            if (Step != RitualStep.Gold || ResourceManager.instance == null) return;
            if (!ResourceManager.instance.CheckMoney(BloodRitualLogic.GoldNeeded))
            {
                GameHelpers.FloatingText(slot + Vector3.up * 1.6f, "Not enough gold", "Grey", 1f, 0.6f);
                return;
            }
            ResourceManager.instance.Spend(BloodRitualLogic.GoldNeeded);
            Record.Set("gold", 1f);
            SoulFx.Coins(slot + Vector3.up * 1.2f);
            StartCoroutine(GoldRain());
            SoundLibrary.PlayLoud(SoundOffering, slot + Vector3.up * 0.5f, 0.95f, 8f);
            Rite(1, $"{BloodRitualLogic.GoldNeeded} gold offered");
        }

        private IEnumerator GoldRain()
        {
            Color gold = new Color(1f, 0.84f, 0.3f), deep = new Color(0.95f, 0.65f, 0.15f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 at = slot + new Vector3(Random.Range(-0.3f, 0.3f), 1.6f, Random.Range(-0.3f, 0.3f));
                Fx.VoxelBurst(at, new[] { gold, deep }, 5, 0.07f, 0.4f, 0.6f, 9.81f);
                yield return new WaitForSeconds(0.06f);
            }
            BloodFx.Splash(slot + Vector3.up * 0.15f, 1.6f);
        }

        private void OpenSacrifice()
        {
            if (Step == RitualStep.Sacrifice) SacrificeUI.Open(this);
        }

        /// <summary>Null if the treasure can be sacrificed, else why not (the same rules as selling it).</summary>
        public static string WhyNot(TreasureDef def) => TreasureSale.WhyNot(def);

        /// <summary>The third rite: one copy of the treasure is given up (its lasting effects undone, as when sold).</summary>
        public bool Sacrifice(TreasureDef def)
        {
            if (Step != RitualStep.Sacrifice || def == null || !TreasureSale.Sell(def)) return false;
            Record.Items.Clear();
            Record.Items.Add(def.Id);
            Record.Set("sacrifice", 1f);
            StartCoroutine(SacrificeFx(RarityInfo.IconColor(def.Rarity)));
            SoundLibrary.PlayLoud(SoundSacrifice, slot + Vector3.up * 1f, 0.95f, 8f);
            Rite(2, $"{def.Name} sacrificed");
            Plugin.Log.LogInfo($"Blood Ritual at {slot}: sacrificed {def.Id}.");
            StartCoroutine(OpenSealLater(1.1f));
            return true;
        }

        /// <summary>The treasure's gem rises over the centre, cracks and bleeds into the circle.</summary>
        private IEnumerator SacrificeFx(Color c)
        {
            var go = new GameObject("TR_SacrificedGem");
            go.transform.position = slot + Vector3.up * 0.4f;
            MeshRenderer halo = SoulFx.GlowBillboard("Halo", go.transform, new Color(c.r, c.g, c.b, 0.7f), 0.9f);
            MeshRenderer core = SoulFx.GlowBillboard("Core", go.transform, Color.Lerp(c, Color.white, 0.6f), 0.3f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                go.transform.position = slot + Vector3.up * (0.4f + 1.2f * Mathf.SmoothStep(0f, 1f, t / 0.9f));
                float pulse = 1f + 0.25f * Mathf.Sin(t * 30f) * t;
                halo.transform.localScale = Vector3.one * 0.9f * pulse;
                SoulFx.SetColor(core, Color.Lerp(Color.Lerp(c, Color.white, 0.6f), BloodFx.BloodLight, t / 0.9f));
                yield return null;
            }
            Vector3 at = go.transform.position;
            Destroy(go);
            Fx.VoxelBurst(at, new[] { c, Color.Lerp(c, Color.white, 0.5f), BloodFx.Blood }, 26, 0.08f, 2.6f, 0.9f, 9.81f);
            Bloom.Spawn(at, BloodFx.BloodLight, 2.2f, 0.4f);
            for (int i = 0; i < 6; i++)
            {
                BloodFx.Wisp(at, slot + new Vector3(Random.Range(-0.3f, 0.3f), 0.1f, Random.Range(-0.3f, 0.3f)), null);
                yield return new WaitForSeconds(0.05f);
            }
        }

        private void Rite(int index, string text)
        {
            SetPillar(index, true, true);
            flash = 1.2f;
            SoundLibrary.PlayLoud(SoundRite, PillarTop(index), 0.9f, 8f);
            GameHelpers.FloatingText(slot + Vector3.up * 2f, text, "Red", 1f, 1.5f);
            Plugin.Log.LogInfo($"Blood Ritual at {slot}: rite {index + 1} done ({text}).");
            RefreshPopup();
        }

        private IEnumerator OpenSealLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            OpenSeal(false);
        }

        /// <summary>The fourth rite begins: the seal over the centre sinks away and the cell can be built on.</summary>
        private void OpenSeal(bool instant)
        {
            if (sealOpen) return;
            sealOpen = true;
            if (centreBox != null) centreBox.SetActive(false);
            if (instant)
            {
                if (seal != null) seal.gameObject.SetActive(false);
            }
            else
            {
                StartCoroutine(SinkSeal());
                SoundLibrary.Play(SoundSeal, slot, 0.9f, 0.03f, 2);
            }
            if (glyph != null) glyph.SetActive(true);
            RefreshPopup();
        }

        private IEnumerator SinkSeal()
        {
            if (seal == null) yield break;
            Vector3 start = seal.localPosition;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
            {
                seal.localPosition = start + new Vector3(Mathf.Sin(t * 70f) * 0.01f * (1f - t), -0.22f * t * t, 0f);
                if (Random.value < 0.3f) Fx.VoxelBurst(slot + new Vector3(Random.Range(-0.45f, 0.45f), 0.1f, Random.Range(-0.45f, 0.45f)),
                                                       new[] { new Color(0.3f, 0.26f, 0.27f), new Color(0.45f, 0.4f, 0.4f) }, 3, 0.05f, 0.8f, 0.5f, 9.81f);
                yield return null;
            }
            seal.gameObject.SetActive(false);
            BloodFx.Splash(slot + Vector3.up * 0.1f, 1.2f);
        }

        // ------------------------------------------------------------------ the kills

        private void OnKilled(KillInfo k)
        {
            if (Step != RitualStep.Kills || entombing || centreTower == null || !Running) return;
            if (!Credits(k)) return;
            Record.Set("kills", Kills + 1);
            Vector3 from = k.Position + Vector3.up * 0.3f;
            BloodFx.Wisp(from, slot + Vector3.up * (towerHeight * 0.5f), () =>
            {
                if (heart != null) flash = Mathf.Max(flash, 0.35f);
            });
            if (Kills % 10 == 0 || Kills >= BloodRitualLogic.KillsNeeded)
                SoundLibrary.Play(SoundDrop, slot + Vector3.up * 0.4f, 0.55f, 0.08f, 3);
            if (Kills >= BloodRitualLogic.KillsNeeded) Rite(3, $"{BloodRitualLogic.KillsNeeded} killing blows");
        }

        /// <summary>
        /// Was this kill the centre tower's killing blow? Exact for vanilla attacks (<see cref="RitualCredit"/>); damage from
        /// outside them (an ascension's own code) counts if it is the centre tower's type and in its reach. Burns, bleeds
        /// and poison don't count.
        /// </summary>
        private bool Credits(KillInfo k)
        {
            Tower t = centreTower;
            if (t == null) return false;
            if (RitualCredit.Known) return RitualCredit.Attacker == t;
            if (k.Killer != t.towerType) return false;
            Vector3 d = k.Position - t.transform.position;
            d.y = 0f;
            return d.magnitude <= t.range + 0.5f;
        }

        /// <summary>The tower (or building) standing in the centre cell.</summary>
        private void ScanCentre()
        {
            Tower found = null;
            GameObject other = null;
            foreach (Collider c in Physics.OverlapSphere(slot + Vector3.up * 0.35f, 0.3f, ~0, QueryTriggerInteraction.Collide))
            {
                if (c == null || c.transform.IsChildOf(structure.transform)) continue;
                Tower t = c.GetComponentInParent<Tower>();
                Vector3 d;
                if (t != null && !LabSpecimen.Is(t))
                {
                    d = t.transform.position - slot;
                    d.y = 0f;
                    if (d.sqrMagnitude < 0.06f) { found = t; break; }
                    continue;
                }
                IBuildable b = c.GetComponentInParent<IBuildable>();
                if (b is MonoBehaviour mb && !(b is Tower))
                {
                    d = mb.transform.position - slot;
                    d.y = 0f;
                    if (d.sqrMagnitude < 0.06f) other = mb.gameObject;
                }
            }
            if (found != centreTower)
            {
                centreTower = found;
                if (found != null) MeasureTower(found.gameObject);
                RefreshPopup();
            }
            if (other != centreOther)
            {
                centreOther = other;
                RefreshPopup();
            }
        }

        private void MeasureTower(GameObject go)
        {
            towerHeight = 1f;
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r is MeshRenderer).ToArray();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            towerHeight = Mathf.Clamp(b.max.y - slot.y, 0.6f, 2.6f);
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (Record == null) return;
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.5f);
            if (Complete)
            {
                if (!entombing && weapon != null) weapon.Tick(Time.deltaTime, Running && Combat);
                UpdateFx(0f);
                UpdateReach();
                RefreshTimer();
                return;
            }
            float infusing = 0f;
            RitualStep step = Step;
            // The mana flows only during waves (mana is made then; between waves the slider would only drain the bank).
            if (step == RitualStep.Mana && Rate > 0 && Running && Combat && ResourceManager.instance != null)
            {
                bool ok = powered;
                int spend = BloodRitualLogic.ManaWanted(Mana, LightningTrapLogic.Meter(ref owed, ref ok, Time.deltaTime, ResourceManager.instance.mana, Rate));
                if (spend > 0)
                {
                    ResourceManager.instance.SpendMana(spend);
                    Record.Set("mana", Mana + spend);
                }
                if (ok != powered) { powered = ok; if (popup.IsOpen) popup.Refresh(); }
                infusing = powered ? Rate / (float)BloodRitualLogic.MaxManaPerSecond : 0f;
                if (Mana >= BloodRitualLogic.ManaNeeded) Rite(0, $"{BloodRitualLogic.ManaNeeded} mana infused");
            }
            else powered = true;
            // The last rite: watch the centre; once the kills are in, the tower standing there is entombed (if it was sold
            // at the last moment, the next tower built there is).
            if ((step == RitualStep.Kills || step == RitualStep.Done) && sealOpen && !entombing && (scanTimer -= Time.deltaTime) <= 0f)
            {
                scanTimer = 0.2f;
                ScanCentre();
            }
            if (step == RitualStep.Done && !entombing && centreTower != null) StartCoroutine(Entomb());
            UpdateFx(infusing);
            RefreshTimer();
        }

        /// <summary>The entombed tower's reach, shown while its popup is open (like a tower's).</summary>
        private void UpdateReach()
        {
            bool show = Complete && popup != null && popup.IsOpen;
            if (show && reach == null)
                reach = PoiReach.Create("TR_RitualReach", structure.transform, slot, (float)BloodRitualLogic.Def(Attack).Range);
            if (reach != null) reach.enabled = show;
        }

        private void RefreshTimer()
        {
            if (popup == null || !popup.IsOpen || (refreshTimer -= Time.deltaTime) > 0f) return;
            refreshTimer = 0.4f;
            RefreshPopup();
        }

        // ------------------------------------------------------------------ looks

        private void BuildFx()
        {
            fx = new GameObject("TR_RitualFx").transform;
            fx.SetParent(structure.transform, false);
            // The blood channel round the circle and the glyph in its centre (seen once the seal is gone).
            channel = AccelFx.MeshObject("RitualChannel", fx, AccelFx.Disc(0.98f, 1.2f, 72, 2, (r, a) => Color.white * (1f - Mathf.Abs(r - 0.5f) * 2f)), out channelMat, additive: true);
            channel.transform.position = slot + Vector3.up * 0.13f;
            glyph = AccelFx.MeshObject("RitualGlyph", fx, AccelFx.Disc(0.36f, 0.46f, 48, 2, (r, a) => Color.white * (1f - Mathf.Abs(r - 0.5f) * 2f) * (0.7f + 0.3f * Mathf.Cos(a * 5f))), out glyphMat, additive: true);
            glyph.transform.position = slot + Vector3.up * 0.12f;
            glyph.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                flames[i] = SoulFx.GlowBillboard("TR_RitualFlame" + i, fx, BloodFx.Blood, 0.5f);
                flames[i].transform.position = PillarTop(i);
                flames[i].enabled = false;
            }
            heart = SoulFx.GlowBillboard("TR_RitualHeart", fx, BloodFx.Blood, 0.8f);
            heart.transform.position = slot + Vector3.up * 0.5f;
            heart.enabled = false;
            // Mana pouring in: motes spiralling down into the centre, blue turning red.
            manaMotes = SoulFx.Particles("TR_RitualMana", fx, BloodFx.Mana, false);
            manaMotes.transform.position = slot + Vector3.up * 2.4f;
            var main = manaMotes.main;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.maxParticles = 400;
            var shape = manaMotes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.9f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = manaMotes.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.4f);
            vel.radial = new ParticleSystem.MinMaxCurve(-0.75f);
            vel.y = new ParticleSystem.MinMaxCurve(-2f);
            vel.x = vel.z = new ParticleSystem.MinMaxCurve(0f);
            var col = manaMotes.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(BloodFx.Mana, 0f), new GradientColorKey(BloodFx.Mana, 0.4f), new GradientColorKey(BloodFx.Blood, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 1f) });
            col.color = g;
            var em = manaMotes.emission;
            em.rateOverTime = 0f;
            manaMotes.Play();
            // Embers rising from the lit pillars and, once entombed, the spikes.
            embers = SoulFx.Particles("TR_RitualEmbers", fx, BloodFx.Blood, true);
            embers.transform.position = slot + Vector3.up * 0.2f;
            var em2 = embers.main;
            em2.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            em2.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            em2.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            var es = embers.shape;
            es.shapeType = ParticleSystemShapeType.Box;
            es.scale = new Vector3(2.6f, 0.1f, 2.6f);
            var ee = embers.emission;
            ee.rateOverTime = 0f;
            embers.Play();
        }

        private void UpdateFx(float infusing)
        {
            if (fx == null) return;
            float t = Time.time;
            float progress = Complete ? 1f : (float)BloodRitualLogic.Progress(Mana, GoldPaid, Sacrificed, Kills);
            // Infusing: motes pour in and the hum swells with the rate.
            infuseShown = Mathf.MoveTowards(infuseShown, infusing, Time.deltaTime * 2f);
            var em = manaMotes.emission;
            em.rateOverTime = 70f * infuseShown;
            if (infuseShown > 0.01f && infuseLoop == null) infuseLoop = SoundLoop.Start(SoundInfuse, structure.transform, 0f, 6f);
            if (infuseLoop != null)
            {
                infuseLoop.Volume = 0.5f + 0.5f * infuseShown;
                infuseLoop.Pitch = 0.85f + 0.3f * infuseShown;
                if (infuseShown <= 0.01f) { Destroy(infuseLoop.gameObject); infuseLoop = null; }
            }
            // The channel fills with the rites, beating like a heart.
            float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2.6f)), 6f);
            channelMat.color = BloodFx.Blood * (0.12f + 0.5f * progress + 0.25f * progress * beat + 0.6f * flash + 0.3f * infuseShown);
            if (glyph != null && glyph.activeSelf)
            {
                glyph.transform.rotation = Quaternion.Euler(0f, t * 25f, 0f);
                float near = centreTower != null ? 0.5f : 1f;
                glyphMat.color = BloodFx.Blood * ((Complete ? 0.2f : 0.45f * near) + 0.2f * beat + 0.5f * flash);
            }
            for (int i = 0; i < 4; i++)
            {
                if (flames[i] == null || !flames[i].enabled) continue;
                float f = 0.55f + 0.2f * Mathf.Sin(t * 9f + i * 2f) * Mathf.Sin(t * 3.3f + i);
                flames[i].transform.localScale = Vector3.one * (0.45f + 0.12f * f + 0.3f * flash);
                SoulFx.SetColor(flames[i], new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, Mathf.Clamp01(0.55f + 0.25f * f + 0.3f * flash)));
            }
            heart.enabled = Complete || (Step == RitualStep.Kills && centreTower != null) || flash > 0.05f;
            if (heart.enabled)
            {
                heart.transform.position = slot + Vector3.up * (Complete ? towerHeight * 1.05f : towerHeight * 0.5f);
                float h = Complete ? 0.25f + 0.3f * beat : 0.2f + 0.2f * beat * progress;
                heart.transform.localScale = Vector3.one * (0.6f + 0.5f * h + 0.6f * flash);
                SoulFx.SetColor(heart, new Color(BloodFx.Blood.r, BloodFx.Blood.g, BloodFx.Blood.b, Mathf.Clamp01(h + 0.5f * flash)));
            }
            var ee = embers.emission;
            int lit = 0;
            for (int i = 0; i < 4; i++) if (RiteDone(i) || Complete) lit++;
            ee.rateOverTime = Complete ? 9f : 1.2f * lit;
        }

        // ------------------------------------------------------------------ entombment

        /// <summary>
        /// The last killing blow: the pillars blaze and beam into the tower, spikes of frozen blood burst out of the ground
        /// ring by ring and close over it, a burst; the tower leaves play (no refund; it no longer counts for its price),
        /// a frozen statue of it stays in the spikes, and the circle starts attacking.
        /// </summary>
        private IEnumerator Entomb()
        {
            entombing = true;
            Tower t = centreTower;
            if (t == null) { entombing = false; yield break; }
            TowerType type = t.towerType;
            TowerKind kind = (TowerKind)System.Enum.Parse(typeof(TowerKind), type.ToString());
            BloodAttack attack = BloodRitualLogic.AttackOf(kind) ?? BloodAttack.Lance;
            Record.Set("attack", (int)attack + 1);
            Record.Set("kind", (int)type + 1);
            MeasureTower(t.gameObject);
            popup.Close();
            // The tower stops: no more attacks, no clicks (its sell button); the centre is the circle's again.
            foreach (Behaviour b in t.GetComponentsInChildren<Behaviour>(true)) b.enabled = false;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (centreBox != null) centreBox.SetActive(true);
            SoundLibrary.PlayLoud(SoundEntomb, slot + Vector3.up * 0.8f, 1f, 12f);
            Plugin.Log.LogInfo($"Blood Ritual at {slot}: entombing the {type} ({BloodRitualLogic.Def(attack).Name}).");

            // Beams from the pillars.
            var beams = new List<LineRenderer>();
            for (int i = 0; i < 4; i++)
            {
                LineRenderer lr = BloodFx.Line("TR_RitualBeam" + i, fx, BloodFx.BloodLight, 0.06f, 2);
                lr.SetPosition(0, PillarTop(i));
                lr.SetPosition(1, slot + Vector3.up * towerHeight * 0.6f);
                beams.Add(lr);
                Bloom.Spawn(PillarTop(i), BloodFx.BloodLight, 1.4f, 0.4f);
            }
            flash = 1.5f;
            float h = towerHeight;
            var rnd = new System.Random(Record.Seed + 77);
            float R() => (float)rnd.NextDouble();
            // Ring by ring, from the edge inwards: short spikes leaning out, then taller, thicker ones leaning in until their
            // tips close over the tower like a cage of crystal (heights in world units; the innermost a little over the
            // tower's own height), and a few low shards hiding its base.
            var rings = new (int count, float radius, float height, float lean, int size, float width)[]
            {
                (12, 1.22f, 0.34f, -0.4f, 0, 0.5f), (8, 0.74f, 0.72f, 0.22f, 1, 0.62f), (6, 0.44f, Mathf.Clamp(h * 1.1f, 0.85f, 2f), 0.42f, 2, 0.72f),
                (5, 0.22f, 0.42f, -0.8f, 1, 0.7f),
            };
            var placed = new List<GameObject>();
            for (int ring = 0; ring < rings.Length; ring++)
            {
                var (count, radius, height, lean, size, width) = rings[ring];
                for (int i = 0; i < count; i++)
                {
                    float a = (i + 0.5f * (ring % 2) + 0.3f * R()) * Mathf.PI * 2f / count;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float r = radius * (0.88f + 0.24f * R());
                    // Leaning in (lean > 0) points the tip towards the middle.
                    Vector3 leanVec = -dir * lean * (0.8f + 0.4f * R());
                    GameObject s = BloodFx.Spike(slot + dir * r, height * (0.85f + 0.3f * R()), leanVec, 0f, false, size, 0.14f, width);
                    s.GetComponent<SpikeMotion>().Hold = true;
                    s.transform.SetParent(structure.transform, true);
                    placed.Add(s);
                    if (i % 3 == 0) BloodFx.ShardBurst(slot + dir * r + Vector3.up * 0.15f, 5, 2f);
                    yield return new WaitForSeconds(0.035f);
                }
                Bloom.Spawn(slot + Vector3.up * 0.4f, BloodFx.Blood, 2.4f + ring * 0.4f, 0.35f);
                flash = 1f;
                yield return new WaitForSeconds(0.2f);
            }
            foreach (LineRenderer lr in beams) if (lr != null) Destroy(lr.gameObject);

            // The tower leaves play; its frozen likeness stays.
            GameObject statue = Statue(t.gameObject);
            Consume(t);
            centreTower = null;
            if (statue != null) BloodShell.Add(statue);
            // The last spike: the crown over the tower.
            GameObject crown = BloodFx.Spike(slot + Vector3.up * (h * 0.95f), 0.5f, Vector3.zero, 0f, false, 1, 0.12f, 0.6f);
            crown.GetComponent<SpikeMotion>().Hold = true;
            crown.transform.SetParent(structure.transform, true);
            Bloom.Spawn(slot + Vector3.up * h * 0.6f, BloodFx.BloodLight, 4.5f, 0.6f);
            Bloom.Spawn(slot + Vector3.up * h * 0.6f, Color.white, 1.8f, 0.25f);
            GroundFlash.Spawn(slot, BloodFx.Blood, 5f, 0.8f);
            BloodFx.ShardBurst(slot + Vector3.up * h * 0.6f, 40, 4f);
            SoulFx.GlowBurst(slot + Vector3.up * h * 0.6f, BloodFx.Blood, 40, 3.4f, 0.22f, 1f, 0.8f);
            flash = 2f;
            if (centreBox != null)
            {
                centreBox.SetActive(true);
                var box = centreBox.GetComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.6f, 0f);
                box.size = new Vector3(1f, 1.2f, 1f);
            }
            if (glyph != null) glyph.SetActive(false);
            GameHelpers.FloatingText(slot + Vector3.up * (h + 1f), BloodRitualLogic.Def(attack).Name, "Red", 1.3f, 2f);
            yield return new WaitForSeconds(0.6f);
            weapon = BloodWeapon.Create(this, attack);
            entombing = false;
        }

        /// <summary>A still copy of the tower's visible meshes (the statue in the spikes), parented to the circle.</summary>
        private GameObject Statue(GameObject tower)
        {
            var root = new GameObject("TR_EntombedTower");
            root.transform.SetParent(structure.transform, false);
            int n = 0;
            foreach (MeshRenderer r in tower.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || r.name.StartsWith("TR_")) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh == SoulFx.FlatQuad || mf.sharedMesh == SoulFx.StandingQuad) continue;
                var part = new GameObject("Part");
                part.transform.SetParent(root.transform, false);
                part.transform.position = r.transform.position;
                part.transform.rotation = r.transform.rotation;
                part.transform.localScale = r.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var copy = part.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", new Color(0.95f, 0.66f, 0.68f, 1f));
                copy.SetPropertyBlock(block);
                n++;
            }
            return n > 0 ? root : null;
        }

        /// <summary>
        /// Takes the tower out of play like a sale (its own clean-up runs: a Radar's plane, a blimp's deck), but the
        /// ritual keeps the refund: it no longer counts for its kind's price and pays nothing back.
        /// </summary>
        private static void Consume(Tower t)
        {
            ResourceManager rm = ResourceManager.instance;
            int before = rm != null ? rm.gold : 0;
            try { t.Demolish(); }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning($"Blood Ritual: demolishing the entombed tower failed ({e.Message}); removing it.");
                if (TowerManager.instance != null) TowerManager.instance.RemoveTower(t, t.towerType);
                Destroy(t.gameObject);
            }
            if (rm != null && rm.gold > before) rm.Spend(rm.gold - before);
        }

        // ------------------------------------------------------------------ hits (fixed damage)

        /// <summary>A fixed hit of the entombed tower, counted (a POI: no treasure or card changes it).</summary>
        internal int Hit(Enemy e, int baseDamage, int h, int a, int s)
        {
            if (!Core.Combat.IsAlive(e)) return 0;
            int dealt = Core.Combat.FixedHit(e, baseDamage, h, a, s);
            // Every hit bleeds: stacks for half the damage dealt (vanilla's bleed, so its ticks and bonuses apply).
            if (e != null && !e.dead && !e.bleedImmune) bleedStacks(e) += BloodRitualLogic.BleedOf(dealt);
            Record.Set("hits", Record.Get("hits") + 1);
            Record.Set("damage", Record.Get("damage") + dealt);
            if (e == null || e.dead) Record.Set("slain", Record.Get("slain") + 1);
            return dealt;
        }

        /// <summary>Monsters alive within a horizontal distance of the centre.</summary>
        internal List<Enemy> InReach(float range) => Core.Combat.EnemiesInRadius(slot, range);

        // ------------------------------------------------------------------ dev tools

        /// <summary>Dev console and scenarios: completes rites at once.</summary>
        public void DevInfuse(int mana)
        {
            if (Step != RitualStep.Mana) return;
            Record.Set("mana", Mathf.Min(BloodRitualLogic.ManaNeeded, Mana + Mathf.Max(0, mana)));
            if (Mana >= BloodRitualLogic.ManaNeeded) Rite(0, $"{BloodRitualLogic.ManaNeeded} mana infused");
        }

        public void DevSacrificeAny()
        {
            if (Step != RitualStep.Sacrifice) return;
            Record.Items.Clear();
            Record.Items.Add("dev");
            Record.Set("sacrifice", 1f);
            Rite(2, "a treasure sacrificed");
            OpenSeal(false);
        }

        public void DevKills(int n)
        {
            if (Step != RitualStep.Kills) return;
            Record.Set("kills", Mathf.Min(BloodRitualLogic.KillsNeeded, Kills + Mathf.Max(0, n)));
            if (Kills >= BloodRitualLogic.KillsNeeded) Rite(3, $"{BloodRitualLogic.KillsNeeded} killing blows");
        }

        /// <summary>
        /// Dev console: the first three rites done at once (no costs), the seal open; the caller builds a tower in the
        /// centre and adds the kills.
        /// </summary>
        public void DevRites()
        {
            if (Complete) return;
            Record.Set("mana", BloodRitualLogic.ManaNeeded);
            Record.Set("gold", 1f);
            if (!Sacrificed)
            {
                Record.Items.Clear();
                Record.Items.Add("dev");
                Record.Set("sacrifice", 1f);
            }
            for (int i = 0; i < 3; i++) SetPillar(i, true, false);
            OpenSeal(true);
            RefreshPopup();
        }

        /// <summary>Dev console: an entombed ritual takes the attack of another kind (its statue stays).</summary>
        public bool DevRetomb(TowerType type)
        {
            if (!Complete || !System.Enum.TryParse(type.ToString(), out TowerKind kind)) return false;
            BloodAttack? a = BloodRitualLogic.AttackOf(kind);
            if (a == null) return false;
            Record.Set("kind", (int)type + 1);
            DevWeapon(a.Value);
            return true;
        }

        /// <summary>Scenarios: (re)opens the popup as a click would, closing an open one first.</summary>
        public void DevOpenPopup()
        {
            popup?.Close();
            OpenPopup();
        }

        /// <summary>Scans the centre now (scenarios, right after building there).</summary>
        public void DevScan() => ScanCentre();

        /// <summary>Scenarios: the entombed tower takes another attack (to try each one); its old one stops.</summary>
        public BloodWeapon DevWeapon(BloodAttack a)
        {
            if (!Complete) return null;
            weapon?.Dispose();
            Record.Set("attack", (int)a + 1);
            weapon = BloodWeapon.Create(this, a);
            if (reach != null) { Destroy(reach.gameObject); reach = null; }
            return weapon;
        }
    }

    /// <summary>
    /// The frozen blood round the entombed tower's statue: every mesh drawn again a little larger, translucent and unlit
    /// in deep red, shimmering slowly (the Soul Urn's rune shell, in blood).
    /// </summary>
    internal sealed class BloodShell : MonoBehaviour
    {
        private const float Thickness = 0.05f;
        private readonly List<MeshRenderer> parts = new List<MeshRenderer>();
        private float phase;
        private static Material material;
        private static Material Material => material != null ? material : material = new Material(Fx.GlowMaterial) { name = "TR_BloodShell" };

        public static void Add(GameObject statue)
        {
            var shell = statue.AddComponent<BloodShell>();
            shell.phase = Random.value * 10f;
            foreach (MeshFilter mf in statue.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null || mf.name == "TR_BloodShell") continue;
                var go = new GameObject("TR_BloodShell");
                go.transform.SetParent(mf.transform, false);
                Bounds b = mesh.bounds;
                Vector3 lossy = mf.transform.lossyScale;
                Vector3 scale = new Vector3(Grow(b.size.x * Mathf.Abs(lossy.x)), Grow(b.size.y * Mathf.Abs(lossy.y)), Grow(b.size.z * Mathf.Abs(lossy.z)));
                go.transform.localScale = scale;
                go.transform.localPosition = Vector3.Scale(b.center, Vector3.one - scale);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                shell.parts.Add(r);
            }
        }

        private static float Grow(float worldSize) => worldSize > 1e-4f ? Mathf.Min(1.6f, 1f + 2f * Thickness / worldSize) : 1f;

        private void Update()
        {
            float t = Time.time + phase;
            Color c = Color.Lerp(BloodFx.Blood, BloodFx.Ice, 0.35f + 0.2f * Mathf.Sin(t * 1.3f));
            c.a = 0.17f + 0.06f * Mathf.Sin(t * 2.1f);
            foreach (MeshRenderer r in parts) SoulFx.SetColor(r, c);
        }
    }
}
