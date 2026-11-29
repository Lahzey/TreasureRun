using System;

namespace SfxTool
{
    /// <summary>
    /// The Blood Ritual's sounds (docs/poi-plan.md §10): the rites (mana pouring in, the gold offered, a treasure
    /// sacrificed, a pillar lighting, the seal opening, blood drops for the kills), the entombment, and the entombed
    /// tower's attacks. Loops (infuse, jet, saw, roll, ray) are seamless. Frozen blood is brittle: its cracks and
    /// shatters are ticks and noise, never rings; the magic is a dark choir, a low drone and a heartbeat.
    /// </summary>
    public static partial class Recipes
    {
        // A minor, low: the ritual's chord.
        private const float RitA1 = 55f, RitE2 = 82.41f, RitA2 = 110f, RitC3 = 130.81f, RitE3 = 164.81f, RitA3 = 220f, RitC4 = 261.63f, RitE4 = 329.63f,
                            RitA4 = 440f, RitC5 = 523.25f, RitE5 = 659.25f;

        private static void RegisterBloodRitual()
        {
            Add("pois/blood_ritual/infuse", RitualInfuse);
            Add("pois/blood_ritual/offering", RitualOffering);
            Add("pois/blood_ritual/sacrifice", RitualSacrifice);
            Variants("pois/blood_ritual/blood_drop", 3, BloodDrop);
            Add("pois/blood_ritual/rite", RitualRite);
            Add("pois/blood_ritual/seal_open", RitualSealOpen);
            Add("pois/blood_ritual/entomb", RitualEntomb);
            Variants("pois/blood_ritual/lance", 3, BloodLanceThrow);
            Variants("pois/blood_ritual/erupt", 3, BloodErupt);
            Variants("pois/blood_ritual/zap", 3, BloodZap);
            Add("pois/blood_ritual/jet", BloodJet);
            Add("pois/blood_ritual/rot", BloodRotBurst);
            Add("pois/blood_ritual/saw", () => BloodHeliChop(1f / 0.03f));
            Add("pois/blood_ritual/saw_half", () => BloodHeliChop(0.5f / 0.03f)); // one chop per two blades, for comparison
            Add("pois/blood_ritual/drain", BloodDrain);
            Add("pois/blood_ritual/roll", BloodRoll);
            Variants("pois/blood_ritual/rock_burst", 3, seed => RockBurst(1200 + seed, 1f));     // the Blood Boulder breaking
            Variants("pois/blood_ritual/rock_blast", 3, seed => RockBurst(1210 + seed, 1.8f));   // the Blood Comet's explosion
            Variants("pois/blood_ritual/thorn_land", 3, ThornLand);
            Add("pois/blood_ritual/blade", BloodBlade);
            // The Blood Moon's pitch ladder: one file per rung, each rendered at its pitch with the same timing (a game-side
            // pitch would also slow it down). Rungs 1-4 are the pillars' beams, rung 5 the mega beam (BloodRitualLogic.MoonPitch).
            for (int rung = 0; rung < 5; rung++)
            {
                float pitch = (float)(0.21 * Math.Pow(2, 0.5 * rung));
                Add($"pois/blood_ritual/moon_rung_{rung + 1}", () => BloodMoonStrike(pitch));
            }
            Variants("pois/blood_ritual/raven", 3, BloodRavenCry);
            Add("pois/blood_ritual/ray", BloodRayHum);
            Variants("pois/blood_ritual/volley", 3, BloodVolley);
            Add("pois/blood_ritual/storm", BloodStormLoop);
            Add("pois/blood_ritual/strike", BloodStormStrike);
        }

        /// <summary>A heartbeat: two low thumps ("lub-dub"), the second softer: brown noise and a falling sine under 120 Hz.</summary>
        private static Sound Heartbeat(int seed, float gain = 1f)
        {
            Sound Thump(int s, float g) => Sound.Tone(Wave.Sine, 0.22f, Env.Sweep(70f, 38f, 0.18f), Env.Points(0f, 0f, 0.012f, 1f, 0.22f, 0f)).Gain(0.7f)
                .Mix(Sound.Noise(NoiseColor.Brown, 0.2f, s).LowPass(120f).Envelope(Env.Points(0f, 0f, 0.015f, 1f, 0.2f, 0f)), 0f, 1.4f).Gain(g);
            return Sound.Silence(0.5f).Mix(Thump(seed, 1f), 0f).Mix(Thump(seed + 1, 0.6f), 0.21f).Gain(gain);
        }

        /// <summary>
        /// Brittle cracks of frozen blood: a cluster of bright ticks (2-9 kHz) and a short noise crack, nothing ringing.
        /// <paramref name="count"/> ticks spread over <paramref name="spread"/> seconds.
        /// </summary>
        private static Sound IceCracks(Random rng, int count, float spread, float gain = 1f)
        {
            Sound s = Sound.Silence(spread + 0.06f);
            s = s.Mix(Strike(rng.Next(), 1800f, 260f, 0.03f), 0f, 0.8f);
            for (int i = 0; i < count; i++)
                s = s.Mix(Tick(rng.Next(), 2000f + 6000f * (float)rng.NextDouble(), 0.002f + 0.003f * (float)rng.NextDouble()),
                          spread * (float)Math.Pow(rng.NextDouble(), 1.6), 0.25f + 0.5f * (float)rng.NextDouble());
            return s.Gain(gain);
        }

        // ------------------------------------------------------------------ the rites

        /// <summary>
        /// Mana pouring into the circle (loop, 3 s, seamless): a low drone on A (A1 and E2, saws through a low pass,
        /// beating slowly), a heartbeat at 72 a minute, a shimmer of magic (noise round 3.4 kHz swaying) and bubbles.
        /// The game raises its volume and pitch with the rate. Loudest 50 ms about -16 dBFS.
        /// </summary>
        private static Sound RitualInfuse()
        {
            const float length = 3.333f, overlap = 0.3f, total = length + overlap;
            Sound drone = Sound.Layer(Sound.Tone(Wave.Saw, total, RitA1), Sound.Tone(Wave.Saw, total, RitA1 * 1.006f), Sound.Tone(Wave.Saw, total, RitE2).Gain(0.6f))
                .LowPass(320f).Gain(0.5f);
            Sound shimmer = Sound.Noise(NoiseColor.Pink, total, 901).BandPass(t => 3400f + 500f * (float)Math.Sin(2 * Math.PI * 0.6f * t), 3f)
                .Map((x, t) => x * (0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * 1.8f * t))).Gain(0.25f);
            var rng = new Random(902);
            Sound bubbles = Sound.Silence(total);
            for (float t = 0.05f; t < total - 0.2f; t += 0.12f + 0.25f * (float)rng.NextDouble()) bubbles = bubbles.Mix(Gloop(rng, 0.35f), t);
            Sound beats = Sound.Silence(total);
            for (float t = 0f; t < total - 0.45f; t += 0.8333f) beats = beats.Mix(Heartbeat(903 + (int)(t * 10), 0.9f), t);
            return Seamless(Sound.Layer(drone, shimmer, bubbles, beats), length, overlap).Normalize(-5f);
        }

        /// <summary>
        /// The gold offered (1.8 s): coins pouring in a falling cascade (0-0.7 s), then the circle swallows them: a deep
        /// gulp (a low swoop 95 -> 40 Hz with a thick gloop) and a heartbeat. Loudest 50 ms about -12 dBFS.
        /// </summary>
        private static Sound RitualOffering()
        {
            const float length = 1.8f;
            var rng = new Random(910);
            Sound coins = Sound.Silence(1f);
            for (int i = 0; i < 18; i++)
            {
                float t = 0.7f * (float)Math.Pow(i / 18f, 1.3f) + 0.02f * (float)rng.NextDouble();
                coins = coins.Mix(Coin(rng, 0.95f - 0.15f * i / 18f), t, 0.5f * (1f - 0.5f * i / 18f));
            }
            Sound gulp = Sound.Tone(Wave.Sine, 0.45f, Env.Sweep(95f, 40f, 0.35f), Env.Points(0f, 0f, 0.03f, 1f, 0.45f, 0f))
                .Mix(Sound.Noise(NoiseColor.Pink, 0.35f, 911).BandPass(Env.Sweep(700f, 300f, 0.3f), 3f).Envelope(Env.Points(0f, 0f, 0.02f, 1f, 0.35f, 0f)), 0f, 0.8f);
            return Sound.Silence(length)
                .Mix(coins, 0f)
                .Mix(gulp, 0.72f, 0.9f)
                .Mix(Gloop(rng, 0.6f), 0.78f)
                .Mix(Heartbeat(912, 1.2f), 0.95f)
                .Reverb(room: 0.55f, damp: 0.45f, mix: 0.2f, tail: 0.45f).Trim(length).Fade(0.002f, 0.25f)
                .Normalize(-4f);
        }

        /// <summary>
        /// A treasure sacrificed (2.2 s): the gem rising sings (a glassy tone gliding up a fifth, A5 -> E6), cracks (brittle
        /// ticks and a crack) and the circle answers: a deep boom and a dark choir on A minor swelling out of it, with a
        /// low bell. Loudest 50 ms about -10 dBFS.
        /// </summary>
        private static Sound RitualSacrifice()
        {
            const float length = 2.2f, crack = 0.85f;
            Sound sing = Sound.Layer(Sound.Tone(Wave.Sine, 0.9f, Env.Sweep(880f, 1318.5f, 0.85f), Env.Points(0f, 0f, 0.3f, 0.7f, 0.85f, 1f, 0.9f, 0f)),
                                     Sound.Tone(Wave.Sine, 0.9f, Env.Sweep(1760f * 1.003f, 2637f, 0.85f), Env.Points(0f, 0f, 0.4f, 0.3f, 0.85f, 0.45f, 0.9f, 0f)))
                .Map((x, t) => x * (1f + 0.15f * (float)Math.Sin(2 * Math.PI * 7f * t))).Gain(0.25f);
            var rng = new Random(920);
            Sound boom = Sound.Tone(Wave.Sine, 1.1f, Env.Sweep(68f, 40f, 0.7f), Env.Exp(3.8f, 0.004f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.5f, 921).LowPass(200f).Envelope(Env.Exp(8f, 0.003f)), 0f, 0.9f);
            Sound choir = Choir(length - crack, new[] { RitA2, RitE3, RitA3, RitC4, RitE4 }, 922, t => 0.985f + 0.015f * Math.Min(1f, t / 0.3f), 0.01f)
                .LowPass(1300f).Envelope(Env.Points(0f, 0f, 0.25f, 1f, 0.8f, 0.7f, length - crack, 0f)).Gain(1.8f);
            Sound bell = Modal(RitA2, 1.3f, 2.6f, 0.9f, 0.0015f, (0.5f, 0.4f), (1f, 1f), (1.2f, 0.5f), (1.5f, 0.35f), (2f, 0.3f));
            return Sound.Silence(length)
                .Mix(sing, 0f)
                .Mix(IceCracks(rng, 14, 0.18f), crack, 1.2f)
                .Mix(boom, crack, 0.9f)
                .Mix(choir, crack + 0.02f)
                .Mix(bell, crack + 0.03f, 0.5f)
                .Reverb(room: 0.75f, damp: 0.45f, mix: 0.25f, tail: 0.65f).Trim(length).Fade(0f, 0.35f)
                .Normalize(-2f);
        }

        /// <summary>A drop of blood into the circle (0.4 s): a soft gloop and a wet click, a faint low plop. Quiet.</summary>
        private static Sound BloodDrop(int seed)
        {
            var rng = new Random(930 + seed * 7);
            Sound plop = Sound.Noise(NoiseColor.Brown, 0.12f, rng.Next()).LowPass(260f).Envelope(Env.Points(0f, 0f, 0.008f, 1f, 0.12f, 0f));
            return Sound.Silence(0.4f)
                .Mix(WetClick(rng, 1f, 1800f), 0f)
                .Mix(Gloop(rng, 0.8f), 0.01f)
                .Mix(plop, 0f, 0.7f)
                .Reverb(room: 0.4f, damp: 0.5f, mix: 0.15f, tail: 0.25f).Trim(0.4f).Fade(0.001f, 0.08f)
                .Normalize(-7f);
        }

        /// <summary>
        /// A rite done, its pillar lighting (1.8 s): the brazier catching ("whoomp", noise sweeping 150 -> 700 Hz), a deep
        /// church-bell stroke on A2 (hum, prime, minor tierce, quint, nominal) and a heartbeat under it. Loudest 50 ms about
        /// -11 dBFS.
        /// </summary>
        private static Sound RitualRite()
        {
            const float length = 1.8f;
            Sound whoomp = Sound.Noise(NoiseColor.Pink, 0.55f, 940).BandPass(Env.Sweep(150f, 700f, 0.35f), 1f).Envelope(Env.Points(0f, 0f, 0.08f, 1f, 0.55f, 0f));
            Sound bell = Modal(RitA2, length, 2.2f, 0.85f, 0.0015f, (0.5f, 0.6f), (1f, 1f), (1.19f, 0.55f), (1.5f, 0.4f), (2f, 0.35f), (2.52f, 0.15f))
                .Mix(Strike(941, 900f, 220f, 0.02f), 0f, 0.35f);
            return Sound.Silence(length)
                .Mix(whoomp, 0f, 0.8f)
                .Mix(bell, 0.06f, 0.75f)
                .Mix(Heartbeat(942, 1.1f), 0.12f)
                .Reverb(room: 0.7f, damp: 0.45f, mix: 0.24f, tail: 0.6f).Trim(length).Fade(0f, 0.3f)
                .Normalize(-3f);
        }

        /// <summary>
        /// The seal sinking (1.2 s): stone grinding on stone (brown and pink noise through a band round 220-500 Hz, in
        /// rough grains), grit, a low rumble, then a heavy thud and a splash as it settles. Loudest 50 ms about -14 dBFS.
        /// </summary>
        private static Sound RitualSealOpen()
        {
            const float length = 1.2f;
            var rng = new Random(950);
            Sound grind = Sound.Noise(NoiseColor.Brown, 0.9f, 951).BandPass(t => 260f + 160f * (float)Math.Sin(2 * Math.PI * 3.1f * t), 1.4f)
                .Mix(Rattle(952, 0.9f, Env.Points(0f, 0f, 0.08f, 1f, 0.8f, 0.6f, 0.9f, 0f), 300f, 2200f), 0f, 0.5f)
                .Envelope(Env.Points(0f, 0f, 0.06f, 1f, 0.75f, 0.8f, 0.9f, 0f));
            Sound thud = Slam(953, 55f, 320f, 0.5f);
            return Sound.Silence(length)
                .Mix(grind, 0f, 1f)
                .Mix(Clatter(rng, 5, 0.06f, 0.4f).HighPass(1500f), 0.15f)
                .Mix(thud, 0.82f, 0.7f)
                .Mix(Splat(rng, 0.35f), 0.84f, 0.5f)
                .Reverb(room: 0.5f, damp: 0.5f, mix: 0.16f, tail: 0.35f).Trim(length).Fade(0.01f, 0.15f)
                .Normalize(-1f);
        }

        /// <summary>
        /// The entombment (3.6 s). The pillars beam in: a dark choir swelling on A minor with a rising rush of air
        /// (0-0.7 s). The spikes burst out ring by ring: three volleys of brittle ice cracks over a grinding low rumble
        /// (0.6-2.2 s), each volley led by a low thump. The crown: a deep boom, a big shattering crack, and the chord
        /// ringing out with a high bell an octave over the choir, falling to a minor third. Loud: an event seen from afar
        /// (loudest 50 ms about -8 dBFS).
        /// </summary>
        private static Sound RitualEntomb()
        {
            const float length = 3.6f, crown = 2.3f;
            var rng = new Random(960);
            Sound swell = Choir(crown + 0.2f, new[] { RitA2, RitE3, RitA3, RitC4 }, 961, t => 0.97f + 0.03f * Math.Min(1f, t / crown), 0.012f)
                .LowPass(1200f).Envelope(Env.Points(0f, 0f, 0.7f, 0.8f, crown, 1f, crown + 0.2f, 0f)).Gain(2.2f);
            Sound rush = Sound.Noise(NoiseColor.Pink, 0.8f, 962).BandPass(Env.Sweep(250f, 2500f, 0.7f), 1.1f).Envelope(Env.Points(0f, 0f, 0.6f, 1f, 0.8f, 0f)).Gain(0.5f);
            Sound rumble = Sound.Noise(NoiseColor.Brown, 1.8f, 963).LowPass(160f)
                .Map((x, t) => x * (0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * 5.5f * t))).Envelope(Env.Points(0f, 0f, 0.2f, 1f, 1.6f, 0.8f, 1.8f, 0f));
            Sound s = Sound.Silence(length).Mix(swell, 0f).Mix(rush, 0f).Mix(rumble, 0.55f, 0.9f);
            float[] volleys = { 0.62f, 1.15f, 1.65f };
            for (int v = 0; v < volleys.Length; v++)
            {
                Sound thump = Sound.Tone(Wave.Sine, 0.3f, Env.Sweep(85f, 45f, 0.25f), Env.Exp(10f, 0.003f))
                    .Mix(Sound.Noise(NoiseColor.Brown, 0.2f, 964 + v).LowPass(200f).Envelope(Env.Exp(18f, 0.002f)), 0f, 0.8f);
                s = s.Mix(thump, volleys[v], 0.6f + 0.15f * v)
                     .Mix(IceCracks(rng, 18 + 6 * v, 0.42f), volleys[v] + 0.01f, 0.8f + 0.15f * v);
            }
            Sound boom = Sound.Tone(Wave.Sine, 1.3f, Env.Sweep(62f, 34f, 0.9f), Env.Exp(2.8f, 0.004f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.7f, 970).LowPass(240f).Envelope(Env.Exp(5f, 0.003f)), 0f, 1.1f);
            Sound shatter = IceCracks(rng, 40, 0.35f, 1.3f).Mix(IcicleShatter(971), 0.02f, 0.6f);
            Sound chord = Choir(length - crown, new[] { RitA2, RitE3, RitA3, RitC4, RitE4, RitA4 }, 972, null, 0.01f)
                .LowPass(1800f).Envelope(Env.Points(0f, 0f, 0.08f, 1f, 0.6f, 0.7f, length - crown, 0f)).Gain(1.4f);
            Sound bell = Bell(RitA4 * 2f, 1.3f, 1.8f, 2.6f).Mix(Bell(RitC5 * 2f, 1.1f, 1.6f, 3f), 0.12f, 0.6f);
            return s.Mix(boom, crown, 1.1f)
                .Mix(shatter, crown, 1f)
                .Mix(chord, crown)
                .Mix(bell, crown + 0.04f, 0.22f)
                .Reverb(room: 0.8f, damp: 0.45f, mix: 0.26f, tail: 0.7f).Trim(length).Fade(0f, 0.45f)
                .Normalize(-1.5f).Drive(1.5f).Normalize(-2f);
        }

        // ------------------------------------------------------------------ the entombed tower

        /// <summary>
        /// The Blood Lance thrown (0.55 s): a heavy bow-like "thwump" (a falling low sine and a noise thump), an icy whoosh
        /// (noise sweeping up 1.2 -> 4 kHz) and two faint crystal glints. Loudest 50 ms about -16 dBFS (it fires often).
        /// </summary>
        private static Sound BloodLanceThrow(int seed)
        {
            var rng = new Random(980 + seed * 11);
            float f = 1.1f + 0.2f * (float)rng.NextDouble();
            Sound thwump = Sound.Tone(Wave.Sine, 0.2f, Env.Sweep(140f * f, 60f, 0.18f), Env.Exp(18f, 0.002f))
                .Mix(Sound.Noise(NoiseColor.Pink, 0.12f, rng.Next()).LowPass(900f).Envelope(Env.Exp(40f, 0.001f)), 0f, 0.7f);
            Sound whoosh = Sound.Noise(NoiseColor.White, 0.45f, rng.Next()).BandPass(Env.Sweep(1200f * f, 4000f * f, 0.4f), 1.6f)
                .Envelope(Env.Points(0f, 0f, 0.04f, 1f, 0.2f, 0.5f, 0.45f, 0f)).Gain(0.6f);
            Sound glints = Bell(4200f * f, 0.25f, 1f, 16f).Mix(Bell(5600f * f, 0.2f, 1f, 20f), 0.05f, 0.7f).Gain(0.12f);
            return Sound.Silence(0.55f).Mix(thwump, 0f).Mix(whoosh, 0.01f).Mix(glints, 0.03f)
                .Reverb(room: 0.35f, damp: 0.5f, mix: 0.12f, tail: 0.2f).Trim(0.55f).Fade(0.001f, 0.1f).Normalize(-3.5f);
        }

        /// <summary>
        /// Spikes bursting from the ground (0.9 s): a low thump (sine 80 -> 42 Hz, brown noise), a burst of brittle ice
        /// cracks over 0.2 s and a few shards tinkling down. Loudest 50 ms about -12 dBFS.
        /// </summary>
        private static Sound BloodErupt(int seed)
        {
            var rng = new Random(1000 + seed * 13);
            Sound thump = Sound.Tone(Wave.Sine, 0.35f, Env.Sweep(80f + 10f * seed, 42f, 0.3f), Env.Exp(9f, 0.003f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.3f, rng.Next()).LowPass(220f).Envelope(Env.Exp(14f, 0.002f)), 0f, 1f);
            Sound tinkle = Sound.Silence(0.6f);
            for (int i = 0; i < 6; i++) tinkle = tinkle.Mix(Tick(rng.Next(), 3500f + 4000f * (float)rng.NextDouble(), 0.003f), 0.15f + 0.4f * (float)rng.NextDouble(), 0.3f);
            return Sound.Silence(0.9f).Mix(thump, 0f, 0.9f).Mix(IceCracks(rng, 16, 0.2f), 0.005f, 1f).Mix(tinkle, 0f)
                .Reverb(room: 0.45f, damp: 0.5f, mix: 0.16f, tail: 0.3f).Trim(0.9f).Fade(0.001f, 0.15f).Normalize(-3f);
        }

        /// <summary>
        /// Crimson lightning leaping (0.5 s): a dense train of crackles over a darker buzz (90 Hz, ring-modulated) than
        /// the chain lightning's, with a sizzle round 5 kHz. Loudest 50 ms about -12 dBFS.
        /// </summary>
        private static Sound BloodZap(int seed)
        {
            var rng = new Random(1020 + seed * 7);
            const float length = 0.5f;
            Sound crackles = Sound.Silence(length);
            for (float t = 0f; t < length - 0.05f; t += 0.006f + (float)rng.NextDouble() * 0.018f)
                crackles = crackles.Mix(Sound.Noise(NoiseColor.White, 0.02f, rng.Next()).HighPass(1200f).Envelope(Env.Exp(160f, 0.0003f)), t, 0.35f + 0.6f * (float)rng.NextDouble());
            Sound buzz = Sound.Tone(Wave.Saw, length, 90f + 6f * seed).RingMod(_ => 260f).LowPass(1800f).Gain(0.7f);
            Sound sizzle = Sound.Noise(NoiseColor.White, length, rng.Next()).BandPass(5000f, 2f).Gain(0.25f);
            return Sound.Layer(crackles, buzz, sizzle).Envelope(Env.Points(0f, 1f, 0.25f, 0.8f, length, 0f))
                .Reverb(room: 0.4f, mix: 0.12f, tail: 0.2f).Normalize(-3f);
        }

        /// <summary>
        /// Boiling blood jetting out (loop, 2 s, seamless): a roaring hiss (noise round 2.6 kHz with a 9 Hz flutter), a low
        /// rush, and bubbles bursting. Loudest 50 ms about -16 dBFS.
        /// </summary>
        private static Sound BloodJet()
        {
            const float length = 2f, overlap = 0.25f, total = length + overlap;
            Sound hiss = Sound.Noise(NoiseColor.White, total, 1040).BandPass(2600f, 1.2f).Map((x, t) => x * (0.8f + 0.2f * (float)Math.Sin(2 * Math.PI * 9f * t))).Gain(0.5f);
            Sound rush = Sound.Noise(NoiseColor.Pink, total, 1041).LowPass(450f).Gain(0.6f);
            var rng = new Random(1042);
            Sound bubbles = Sound.Silence(total);
            for (float t = 0.02f; t < total - 0.15f; t += 0.04f + 0.08f * (float)rng.NextDouble()) bubbles = bubbles.Mix(Gloop(rng, 0.5f + 0.4f * (float)rng.NextDouble()), t);
            return Seamless(Sound.Layer(hiss, rush, bubbles), length, overlap).Normalize(-3f);
        }

        /// <summary>
        /// A glob of rot bursting into its cloud (0.9 s): a wet splat and a gassy fizz (noise round 1.6 kHz, fading slowly)
        /// with bubbles. Loudest 50 ms about -15 dBFS.
        /// </summary>
        private static Sound BloodRotBurst()
        {
            var rng = new Random(1060);
            Sound fizz = Sound.Noise(NoiseColor.Pink, 0.8f, 1061).BandPass(1600f, 1.5f).Envelope(Env.Points(0f, 0f, 0.05f, 1f, 0.8f, 0f)).Gain(0.5f);
            Sound s = Sound.Silence(0.9f).Mix(Splat(rng, 0.5f), 0f, 0.9f).Mix(fizz, 0.04f);
            for (int i = 0; i < 6; i++) s = s.Mix(Gloop(rng, 0.4f), 0.1f + 0.6f * (float)rng.NextDouble());
            return s.Reverb(room: 0.4f, damp: 0.5f, mix: 0.15f, tail: 0.25f).Trim(0.9f).Fade(0.001f, 0.15f).Normalize(-1f).Drive(2f).Normalize(-1.5f);
        }

        /// <summary>
        /// The Blood Maelstrom's loop: a helicopter's beat, one chop per blade thrown (<paramref name="rate"/> a second, the
        /// attack's rate; the user's helicopter reference chops every 60 ms). Each chop is a dark blade slap (pink noise round
        /// 420 Hz and 1 kHz, low-passed: the reference has almost nothing above 2 kHz; 1.5 ms attack, gone in about two
        /// thirds of the period) with a low whump (110 to 70 Hz), each a little louder or softer; under them the rotor's
        /// drone (brown noise below 220 Hz, a band round 320 Hz, 62 and 124 Hz), swelling with every chop. Seamless: the
        /// loop and its crossfade hold whole periods.
        /// </summary>
        private static Sound BloodHeliChop(float rate)
        {
            float period = 1f / rate, length = 1.2f, overlap = 4f * period, total = length + overlap;
            var rng = new Random(1090);
            float Pulse(float t) => (float)Math.Exp(-(t % period) / (0.3f * period));
            Sound drone = Sound.Layer(
                    Sound.Noise(NoiseColor.Brown, total, 1091).LowPass(220f).Gain(0.7f),
                    Sound.Noise(NoiseColor.Pink, total, 1092).BandPass(320f, 0.7f).LowPass(1200f).Gain(0.7f),
                    Sound.Tone(Wave.Sine, total, 62f).Gain(0.22f),
                    Sound.Tone(Wave.Sine, total, 124f).Gain(0.08f))
                .Map((x, t) => x * (0.6f + 0.4f * Pulse(t)));
            float slapLength = Math.Min(0.03f, 0.7f * period);
            Sound slaps = Sound.Silence(total + slapLength);
            for (int k = 0; k * period < total; k++)
            {
                float g = 0.8f + 0.35f * (float)rng.NextDouble();
                Func<float, float> env = Env.Points(0f, 0f, 0.0015f, 1f, slapLength * 0.35f, 0.3f, slapLength, 0f);
                Sound slap = Sound.Layer(
                        Sound.Noise(NoiseColor.Pink, slapLength, 1100 + k).BandPass(420f, 0.7f).LowPass(1600f).Envelope(env).Gain(1.7f),
                        Sound.Noise(NoiseColor.Pink, slapLength, 1500 + k).BandPass(1000f, 1f).LowPass(1800f).Envelope(env).Gain(0.55f),
                        Sound.Tone(Wave.Sine, slapLength, Env.Sweep(110f, 70f, slapLength), env).Gain(0.8f));
                slaps = slaps.Mix(slap, k * period, g);
            }
            // Soft-limited: the chops' peaks stay, the beat between them rises (the user asked for it 10 dB louder; the rest is layers in game).
            return Seamless(Sound.Layer(drone, slaps.Trim(total)), length, overlap).Normalize(-1f).Drive(2.5f).Normalize(-1.5f);
        }

        /// <summary>
        /// Tendrils draining blood (1 s): four wet sucking gulps (pink noise in a narrow band sliding down 1.3 kHz -> 450 Hz)
        /// over a low throb, and a gloop at the end. Loudest 50 ms about -15 dBFS.
        /// </summary>
        private static Sound BloodDrain()
        {
            var rng = new Random(1100);
            Sound s = Sound.Silence(1f);
            for (int i = 0; i < 4; i++)
            {
                float len = 0.16f + 0.05f * (float)rng.NextDouble();
                Sound suck = Sound.Noise(NoiseColor.Pink, len, rng.Next()).BandPass(Env.Sweep(1300f - 100f * i, 450f, len), 4f)
                    .Envelope(Env.Points(0f, 0f, len * 0.3f, 1f, len, 0f));
                s = s.Mix(suck, 0.05f + 0.18f * i, 0.9f - 0.12f * i);
            }
            Sound throb = Sound.Tone(Wave.Sine, 1f, 58f).Map((x, t) => x * (float)Math.Pow(Math.Max(0, Math.Sin(2 * Math.PI * 5.5f * t)), 3)).Envelope(Env.Points(0f, 0f, 0.1f, 1f, 1f, 0f)).Gain(0.5f);
            return s.Mix(throb, 0f).Mix(Gloop(rng, 0.7f), 0.8f)
                .Reverb(room: 0.4f, damp: 0.5f, mix: 0.14f, tail: 0.2f).Trim(1f).Fade(0.002f, 0.12f).Normalize(-6f);
        }

        /// <summary>
        /// The Blood Boulder rolling (loop, 2 s, seamless): a heavy, low roll. A rumble of brown noise under 160 Hz swelling
        /// with each turn (2.5 a second), a low thump (65 to 45 Hz) where the boulder lands on its flat sides, and a dark
        /// crunch of gravel under it (grains 250 Hz - 1.1 kHz, quiet). Nothing bright: an earlier version's clicks at 2-5 kHz
        /// made it sound small and high. Soft-limited, so it carries.
        /// </summary>
        private static Sound BloodRoll()
        {
            const float length = 2f, overlap = 0.4f, total = length + overlap;
            var rng = new Random(1120);
            Sound rumble = Sound.Noise(NoiseColor.Brown, total, 1121).LowPass(160f)
                .Map((x, t) => x * (0.65f + 0.35f * (float)Math.Sin(2 * Math.PI * 2.5f * t)));
            Sound thumps = Sound.Silence(total + 0.3f);
            for (int k = 0; k * 0.4f < total; k++)
            {
                float at = k * 0.4f + 0.03f * (float)rng.NextDouble();
                Sound thump = Sound.Tone(Wave.Sine, 0.25f, Env.Sweep(65f, 45f, 0.2f), Env.Exp(14f, 0.004f))
                    .Mix(Sound.Noise(NoiseColor.Brown, 0.15f, rng.Next()).LowPass(200f).Envelope(Env.Exp(22f, 0.004f)), 0f, 0.8f);
                thumps = thumps.Mix(thump, at, 0.7f + 0.4f * (float)rng.NextDouble());
            }
            Sound crunch = Sound.Silence(total);
            for (float t = 0.01f; t < total - 0.05f; t += 0.02f + 0.05f * (float)rng.NextDouble())
                crunch = crunch.Mix(Sound.Noise(NoiseColor.Pink, 0.025f, rng.Next()).BandPass(250f + 850f * (float)rng.NextDouble(), 1.2f)
                    .Envelope(Env.Exp(90f, 0.002f)), t, 0.15f + 0.2f * (float)rng.NextDouble());
            return Seamless(Sound.Layer(rumble, thumps.Trim(total), crunch), length, overlap).Normalize(-1f).Drive(2f).Normalize(-1.5f);
        }

        /// <summary>
        /// Rock bursting apart. <paramref name="size"/> 1 is the Blood Boulder breaking at the end of its roll (1 s);
        /// larger is the Blood Comet's explosion. Parts: a dark crack (noise high-passed at 500 Hz, 20 ms, no ring: rock, not
        /// glass), a body thump (a sine falling from 80/size^0.5 Hz to half, with low brown noise), debris knocking down
        /// (short stone clacks at 400 Hz - 1.8 kHz, thinning out), gravel pattering (dark grains) and a dust whoosh. Larger
        /// sizes add a rolling ground rumble (brown noise under 110 Hz trembling at 7-13 Hz, dying over a second and a half)
        /// and a bigger room, so the ground seems to shake after it.
        /// </summary>
        private static Sound RockBurst(int seed, float size)
        {
            var rng = new Random(seed);
            float length = 1f + 1.2f * (size - 1f), deep = 1f / (float)Math.Sqrt(size);
            Sound crack = Sound.Noise(NoiseColor.White, 0.025f, rng.Next()).HighPass(500f).LowPass(5000f).Envelope(Env.Exp(160f, 0.0005f));
            Sound body = Sound.Tone(Wave.Sine, 0.35f * size, Env.Sweep(80f * deep, 40f * deep, 0.3f * size), Env.Exp(7f / size, 0.002f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.4f * size, rng.Next()).LowPass(300f).Envelope(Env.Exp(9f / size, 0.002f)), 0f, 1.2f);
            Sound debris = Sound.Silence(length);
            int knocks = (int)(18 * size);
            for (int i = 0; i < knocks; i++)
            {
                float u = (float)rng.NextDouble();
                float at = 0.03f + 0.55f * size * u * u;                       // most early, a few late
                float band = 400f + 1400f * (float)rng.NextDouble();
                Sound knock = Sound.Noise(NoiseColor.Pink, 0.03f, rng.Next()).BandPass(band, 2.5f).Envelope(Env.Exp(120f, 0.001f));
                debris = debris.Mix(knock, at, (0.35f + 0.5f * (float)rng.NextDouble()) * (1f - 0.7f * u));
            }
            Sound gravel = Sound.Silence(length);
            for (float t = 0.08f; t < 0.7f * size; t += 0.012f + 0.03f * (float)rng.NextDouble())
                gravel = gravel.Mix(Sound.Noise(NoiseColor.Pink, 0.015f, rng.Next()).BandPass(300f + 700f * (float)rng.NextDouble(), 1.5f)
                    .Envelope(Env.Exp(150f, 0.001f)), t, 0.12f * (1f - t / (0.7f * size)));
            Sound dust = Sound.Noise(NoiseColor.Pink, 0.5f * size, rng.Next()).LowPass(1400f).Envelope(Env.Points(0f, 0f, 0.02f, 1f, 0.5f * size, 0f)).Gain(0.25f);
            Sound s = Sound.Silence(length)
                .Mix(crack, 0f, 0.9f)
                .Mix(body, 0f, 1f)
                .Mix(debris, 0f, 0.8f)
                .Mix(gravel, 0f)
                .Mix(dust, 0.01f);
            if (size > 1f)
            {
                float rumbleLength = 1.6f * (size - 0.5f);
                float tremor = 7f + 6f * (float)rng.NextDouble();
                Sound rumble = Sound.Noise(NoiseColor.Brown, rumbleLength, rng.Next()).LowPass(110f)
                    .Map((x, t) => x * (0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * tremor * t + Math.Sin(2 * Math.PI * 1.7f * t))))
                    .Envelope(Env.Points(0f, 0f, 0.06f, 1f, 0.4f, 0.7f, rumbleLength, 0f));
                s = s.Mix(rumble, 0.02f, 0.9f);
            }
            return s.Reverb(room: 0.45f + 0.15f * (size - 1f), damp: 0.6f, mix: 0.12f + 0.08f * (size - 1f), tail: 0.3f + 0.35f * (size - 1f))
                .Trim(length).Fade(0.0005f, 0.25f).Normalize(-1f).Drive(2f).Normalize(-1.5f);
        }

        /// <summary>
        /// A thorn landing in the dirt (0.2 s): a short dull thud (a sine from 120 to 60 Hz, gone in 0.1 s, with low brown
        /// noise), a soft dirt impact (noise low-passed at 900 Hz, 30 ms) and a few crumbs falling back. Like the Blood
        /// Blade's impact, much smaller; played quietly.
        /// </summary>
        private static Sound ThornLand(int seed)
        {
            var rng = new Random(seed * 7 + 1190);
            float pitch = 0.9f + 0.2f * (float)rng.NextDouble();
            Sound thud = Sound.Tone(Wave.Sine, 0.14f, Env.Sweep(120f * pitch, 60f * pitch, 0.1f), Env.Exp(28f, 0.002f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.1f, rng.Next()).LowPass(250f).Envelope(Env.Exp(35f, 0.002f)), 0f, 0.9f);
            Sound dirt = Sound.Noise(NoiseColor.Pink, 0.04f, rng.Next()).LowPass(900f).Envelope(Env.Exp(70f, 0.001f));
            Sound crumbs = Sound.Silence(0.2f);
            for (int i = 0; i < 4; i++)
                crumbs = crumbs.Mix(Sound.Noise(NoiseColor.Pink, 0.012f, rng.Next()).BandPass(500f + 600f * (float)rng.NextDouble(), 1.5f)
                    .Envelope(Env.Exp(200f, 0.001f)), 0.03f + 0.12f * (float)rng.NextDouble(), 0.25f);
            return Sound.Silence(0.2f).Mix(thud, 0f).Mix(dirt, 0f, 0.6f).Mix(crumbs, 0f).Fade(0.0005f, 0.05f).Normalize(-2f);
        }

        /// <summary>
        /// The Blood Blade falling (1.2 s): a descending whoosh (noise sweeping 3.2 kHz -> 500 Hz over 0.4 s), then the
        /// impact at 0.42 s: a hard crack, a deep boom and a burst of ice cracks, and the ground cracking under it.
        /// Loudest 50 ms about -11 dBFS.
        /// </summary>
        private static Sound BloodBlade()
        {
            const float length = 1.2f, hit = 0.42f;
            var rng = new Random(1140);
            Sound whoosh = Sound.Noise(NoiseColor.Pink, hit + 0.05f, 1141).BandPass(Env.Sweep(3200f, 500f, hit), 1.3f)
                .Envelope(Env.Points(0f, 0f, hit * 0.7f, 1f, hit + 0.05f, 0f)).Gain(0.8f);
            Sound boom = Sound.Tone(Wave.Sine, 0.7f, Env.Sweep(75f, 38f, 0.5f), Env.Exp(5f, 0.003f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.4f, 1142).LowPass(250f).Envelope(Env.Exp(9f, 0.002f)), 0f, 1f);
            return Sound.Silence(length)
                .Mix(whoosh, 0f)
                .Mix(Strike(1143, 1500f, 200f, 0.04f), hit, 1f)
                .Mix(boom, hit, 1f)
                .Mix(IceCracks(rng, 22, 0.28f), hit + 0.01f, 0.9f)
                .Mix(Rattle(1144, 0.4f, Env.Points(0f, 1f, 0.4f, 0f), 400f, 2500f), hit + 0.02f, 0.3f)
                .Reverb(room: 0.55f, damp: 0.5f, mix: 0.18f, tail: 0.4f).Trim(length).Fade(0f, 0.2f)
                .Normalize(-2f);
        }

        /// <summary>
        /// The Blood Moon striking (1.4 s) at a pitch: a charged whine snapping up (500 -> 1.8 kHz in 0.1 s), the beam's
        /// crack and a deep boom, the nova's rush outwards, and two high bells on A minor ringing over it. Transposed by
        /// <paramref name="pitch"/> the way a pitch shift that keeps the length does it, but exactly: every frequency (the
        /// whine, the bells, the rush's band, the crack's high pass, the boom) is scaled, every time and decay kept, so each
        /// rung lasts 1.4 s. The boom stops at 0.55 (down to 39 -> 20 Hz), below that it would sink out of hearing; the
        /// ice crackle is a texture and keeps its pitch. Each rung is levelled to the same loudness.
        /// </summary>
        private static Sound BloodMoonStrike(float pitch)
        {
            const float length = 1.4f, hit = 0.1f;
            float low = Math.Max(0.55f, pitch);
            Sound whine = Sound.Tone(Wave.Saw, 0.14f, Env.Sweep(500f * pitch, 1800f * pitch, 0.1f), Env.Points(0f, 0f, 0.09f, 1f, 0.14f, 0f))
                .LowPass(3000f * pitch).Gain(0.3f);
            Sound boom = Sound.Tone(Wave.Sine, 0.9f, Env.Sweep(70f * low, 36f * low, 0.6f), Env.Exp(4f, 0.003f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.5f, 1161).LowPass(260f * low).Envelope(Env.Exp(7f, 0.002f)), 0f, 1f);
            Sound rush = Sound.Noise(NoiseColor.Pink, 0.6f, 1162).BandPass(Env.Sweep(600f * pitch, 2400f * pitch, 0.4f), 1.1f)
                .Envelope(Env.Points(0f, 0f, 0.05f, 1f, 0.6f, 0f)).Gain(0.6f);
            Sound bells = Bell(RitE5 * 2f * pitch, 1.1f, 1.6f, 3f).Mix(Bell(RitC5 * 2f * pitch, 1f, 1.5f, 3.4f), 0.06f, 0.7f).Gain(0.25f);
            return Sound.Silence(length)
                .Mix(whine, 0f)
                .Mix(Strike(1163, 1400f * pitch, 180f, 0.04f), hit, 1f)
                .Mix(ChainCrackle(3).Trim(0.25f), hit, 0.35f)
                .Mix(boom, hit, 1f)
                .Mix(rush, hit + 0.02f)
                .Mix(bells, hit + 0.03f)
                .Reverb(room: 0.65f, damp: 0.45f, mix: 0.22f, tail: 0.5f).Trim(length).Fade(0f, 0.25f)
                .LevelRms(-17f, -1.5f);
        }

        /// <summary>
        /// A raven of red ice diving (0.6 s): a harsh "kraa" (a rough saw round 650 Hz through the formants of the vowel,
        /// with a quick fall and a growl of 70 Hz modulation), twice, the second shorter, and a glassy whoosh. Quiet.
        /// </summary>
        private static Sound BloodRavenCry(int seed)
        {
            var rng = new Random(1180 + seed * 5);
            float f = 600f + 120f * (float)rng.NextDouble();
            Sound Kraa(float len, float pitch) =>
                Sound.Tone(Wave.Saw, len, Env.Sweep(f * pitch * 1.15f, f * pitch * 0.85f, len), Env.Points(0f, 0f, 0.015f, 1f, len * 0.7f, 0.7f, len, 0f))
                    .RingMod(_ => 70f).Map((x, t) => x * 0.6f)
                    .BandPass(1100f, 2.5f).Mix(Sound.Noise(NoiseColor.White, len, rng.Next()).BandPass(2400f, 2f).Envelope(Env.Points(0f, 0f, 0.01f, 1f, len, 0f)), 0f, 0.4f);
            Sound whoosh = Sound.Noise(NoiseColor.White, 0.4f, rng.Next()).BandPass(Env.Sweep(2500f, 900f, 0.4f), 1.6f).Envelope(Env.Points(0f, 0f, 0.1f, 1f, 0.4f, 0f)).Gain(0.3f);
            return Sound.Silence(0.6f).Mix(Kraa(0.17f, 1f), 0f).Mix(Kraa(0.11f, 0.94f), 0.21f, 0.7f).Mix(whoosh, 0.15f)
                .Reverb(room: 0.45f, damp: 0.5f, mix: 0.15f, tail: 0.25f).Trim(0.6f).Fade(0.001f, 0.1f).Normalize(-1.5f);
        }

        /// <summary>
        /// The Hemorrhage Ray (loop, 2 s, seamless): a beam's hum (saws at 130 and 131.4 Hz through a low pass), a sizzle
        /// round 5 kHz shimmering 6 times a second and a thin whine at 1.1 kHz. The game raises its pitch with the heat.
        /// Loudest 50 ms about -16 dBFS.
        /// </summary>
        private static Sound BloodRayHum()
        {
            const float length = 2f, overlap = 0.25f, total = length + overlap;
            Sound drone = Sound.Layer(Sound.Tone(Wave.Saw, total, 130f), Sound.Tone(Wave.Saw, total, 131.4f)).LowPass(1500f).Gain(0.5f);
            Sound sizzle = Sound.Noise(NoiseColor.White, total, 1200).BandPass(5000f, 2f).Map((x, t) => x * (0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * 6f * t))).Gain(0.45f);
            Sound whine = Sound.Tone(Wave.Sine, total, t => 1100f + 15f * (float)Math.Sin(2 * Math.PI * 1.5f * t)).Gain(0.12f);
            return Seamless(Sound.Layer(drone, sizzle, whine), length, overlap).Normalize(-8f);
        }

        /// <summary>
        /// A volley of blood bolts raining down (0.4 s): three thin zips falling (noise in a band sliding 4.5 -> 1.6 kHz,
        /// 50 ms each, a few tens of ms apart) and the dull thuds of their landing (a falling 170 Hz sine with a little
        /// pink noise). Quiet: it plays several times a second. Loudest 50 ms about -19 dBFS.
        /// </summary>
        private static Sound BloodVolley(int seed)
        {
            var rng = new Random(1220 + seed * 9);
            Sound s = Sound.Silence(0.4f);
            for (int i = 0; i < 3; i++)
            {
                float at = i * (0.035f + 0.02f * (float)rng.NextDouble());
                float f = 1f + 0.15f * (float)rng.NextDouble();
                Sound zip = Sound.Noise(NoiseColor.White, 0.06f, rng.Next()).BandPass(Env.Sweep(4500f * f, 1600f * f, 0.06f), 2.5f)
                    .Envelope(Env.Points(0f, 0f, 0.015f, 1f, 0.06f, 0f)).Gain(0.5f);
                Sound thud = Sound.Tone(Wave.Sine, 0.09f, Env.Sweep(170f * f, 90f, 0.08f), Env.Exp(35f, 0.002f))
                    .Mix(Sound.Noise(NoiseColor.Pink, 0.05f, rng.Next()).LowPass(1200f).Envelope(Env.Exp(60f, 0.001f)), 0f, 0.5f);
                s = s.Mix(zip, at, 0.8f).Mix(thud, at + 0.06f, 0.9f);
            }
            return s.Reverb(room: 0.3f, damp: 0.5f, mix: 0.1f, tail: 0.15f).Trim(0.4f).Fade(0.001f, 0.08f).Normalize(-4.5f);
        }

        /// <summary>
        /// The Crimson Storm (loop, 3 s, seamless): a low rumble (brown noise under 160 Hz swelling slowly), wind (pink
        /// noise in a band wandering round 600 Hz) and sparse crackles of small lightning. Loudest 50 ms about -18 dBFS.
        /// </summary>
        private static Sound BloodStormLoop()
        {
            const float length = 3f, overlap = 0.4f, total = length + overlap;
            Sound rumble = Sound.Noise(NoiseColor.Brown, total, 1240).LowPass(160f).Map((x, t) => x * (0.7f + 0.3f * (float)Math.Sin(2 * Math.PI * 0.33f * t)));
            Sound wind = Sound.Noise(NoiseColor.Pink, total, 1241).BandPass(t => 600f + 220f * (float)Math.Sin(2 * Math.PI * 0.4f * t), 1.4f)
                .Map((x, t) => x * (0.6f + 0.4f * (float)Math.Sin(2 * Math.PI * 0.27f * t + 1f))).Gain(0.5f);
            var rng = new Random(1242);
            Sound crackles = Sound.Silence(total);
            for (float t = 0.05f; t < total - 0.1f; t += 0.08f + 0.35f * (float)rng.NextDouble())
            {
                int n = 2 + rng.Next(5);
                for (int k = 0; k < n; k++)
                    crackles = crackles.Mix(Sound.Noise(NoiseColor.White, 0.015f, rng.Next()).HighPass(1500f).Envelope(Env.Exp(180f, 0.0003f)),
                                            t + k * (0.004f + 0.01f * (float)rng.NextDouble()), 0.2f + 0.3f * (float)rng.NextDouble());
            }
            return Seamless(Sound.Layer(rumble, wind, crackles.Gain(0.6f)), length, overlap).Normalize(-5.5f);
        }

        /// <summary>
        /// The Crimson Storm's great strike (1.8 s): a split-second rising sizzle, the crack of the bolt (a hard noise
        /// transient and a burst of crackles), a deep boom (sine 62 -> 30 Hz) and thunder rolling away (brown noise under
        /// 320 Hz in irregular swells). Loudest 50 ms about -10 dBFS.
        /// </summary>
        private static Sound BloodStormStrike()
        {
            const float length = 1.8f, hit = 0.06f;
            var rng = new Random(1260);
            Sound sizzle = Sound.Noise(NoiseColor.White, hit + 0.02f, 1261).BandPass(Env.Sweep(2500f, 6000f, hit), 2f)
                .Envelope(Env.Points(0f, 0f, hit, 1f, hit + 0.02f, 0f)).Gain(0.4f);
            Sound boom = Sound.Tone(Wave.Sine, 1f, Env.Sweep(62f, 30f, 0.7f), Env.Exp(3.5f, 0.003f))
                .Mix(Sound.Noise(NoiseColor.Brown, 0.5f, 1262).LowPass(240f).Envelope(Env.Exp(6f, 0.002f)), 0f, 1f);
            Sound roll = Sound.Noise(NoiseColor.Brown, 1.5f, 1263).LowPass(320f)
                .Map((x, t) => x * (0.55f + 0.45f * (float)Math.Abs(Math.Sin(2 * Math.PI * (2.1f * t + 0.6f * t * t)))))
                .Envelope(Env.Points(0f, 0f, 0.12f, 1f, 1.5f, 0f)).Gain(0.7f);
            return Sound.Silence(length)
                .Mix(sizzle, 0f)
                .Mix(Strike(1264, 2200f, 260f, 0.03f), hit, 1f)
                .Mix(ChainCrackle(5).Trim(0.3f), hit, 0.5f)
                .Mix(boom, hit, 1f)
                .Mix(roll, hit + 0.08f)
                .Reverb(room: 0.7f, damp: 0.45f, mix: 0.22f, tail: 0.5f).Trim(length).Fade(0f, 0.3f)
                .Normalize(-2f);
        }
    }
}
