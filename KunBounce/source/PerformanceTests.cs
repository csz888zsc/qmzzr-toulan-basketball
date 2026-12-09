using System;
using System.Collections.Generic;
using System.Reflection;

namespace KunBounce
{
    internal static class PerformanceTests
    {
        internal static void Run(Action<string, Action> check)
        {
            check("Voice rotation covers every enabled scene clip before repeating", delegate
            {
                VoiceRotation rotation = new VoiceRotation(); Preferences settings = new Preferences();
                settings.FavoriteVoices.Add("fun"); Random random = new Random(5);
                HashSet<string> seen = new HashSet<string>();
                int expected = 0;
                foreach (VoiceEntry entry in VoiceCatalog.All) if (entry.Scenes.Contains("|score|")) expected++;
                for (int index = 0; index < expected; index++)
                {
                    VoiceEntry entry = rotation.Pick("score", settings, random);
                    Tests.Assert(entry != null && seen.Add(entry.Id), "Program repeated before exhausting rotation"); rotation.Mark(entry.Id);
                }
                Tests.Assert(seen.Count == expected, "Missing scene clip");
            });
            check("Disabled programs are excluded and single enabled program remains playable", delegate
            {
                VoiceRotation rotation = new VoiceRotation(); Preferences settings = new Preferences(); Random random = new Random(1);
                foreach (VoiceEntry entry in VoiceCatalog.All) if (entry.Id != "turn") settings.DisabledVoices.Add(entry.Id);
                Tests.Assert(rotation.Pick("miss", settings, random).Id == "turn", "Enabled clip unavailable");
                rotation.Mark("turn");
                Tests.Assert(rotation.Pick("miss", settings, random).Id == "turn", "Only enabled clip went silent");
                settings.DisabledVoices.Add("turn");
                Tests.Assert(rotation.Pick("miss", settings, random) == null, "Disabled clip selected");
            });
            check("Busy reactions queue with priority, bounded capacity and coalescing", delegate
            {
                ReactionQueue queue = new ReactionQueue();
                queue.Add("hit", false, 0, 0); queue.Add("score", true, 2, 0); queue.Add("score", true, 2, 1);
                Tests.Assert(queue.Count == 2, "Repeated event grew queue");
                queue.Add("startup", true, 3, 1); queue.Add("miss", true, 1, 1);
                Tests.Assert(queue.Count == 3 && queue.Take(2).Scene == "startup" && queue.Take(2).Scene == "score", "Priority or capacity failed");
                Tests.Assert(queue.Take(2).Scene == "miss", "Newest performance lost");
            });
            check("Stale queued events expire and stop clears all pending speech", delegate
            {
                ReactionQueue queue = new ReactionQueue(); queue.Add("hit", false, 0, 0);
                Tests.Assert(queue.Take(5) == null, "Old hit played late");
                queue.Add("miss", true, 1, 0); Tests.Assert(queue.Take(31) == null, "Old performance survived");
                queue.Add("score", true, 2, 40); queue.Clear(); Tests.Assert(queue.Count == 0, "Queue not cleared");
            });
            check("Natural playback stays intact and next clip starts after completion", delegate
            {
                VoiceGate gate = new VoiceGate { Cooldown = 1 };
                Tests.Assert(gate.TryStart(0, 3.2, false), "Clip rejected");
                Tests.Assert(!gate.Ready(2) && !gate.TryStart(2, 1, false), "Clip interrupted");
                Tests.Assert(gate.Ready(3.6) && gate.TryStart(3.6, 1, false), "Queued follow-up cannot start");
            });
            check("Startup selects the original-recording introduction, not a random syllable", delegate
            {
                VoiceEntry entry = new VoiceRotation().Pick("startup", new Preferences(), new Random(2));
                Tests.Assert(entry != null && entry.Id == "practice", "Wrong opening clip");
            });
            check("Only standalone recordings are catalogued and embedded", delegate
            {
                HashSet<string> allowed = new HashSet<string>(new string[] { "practice", "greeting", "turn", "face", "fun", "light", "combo", "ay", "aiya", "aa", "wzdsn", "hahaha", "hh", "whaha", "mck" });
                foreach (VoiceEntry entry in VoiceCatalog.All) Tests.Assert(allowed.Remove(entry.Id), "Unexpected or duplicate audio " + entry.Id);
                Tests.Assert(allowed.Count == 0, "Missing standalone clip");
                HashSet<string> resources = new HashSet<string>();
                foreach (string resource in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                    if (resource.StartsWith("audio.")) resources.Add(resource);
                foreach (VoiceEntry entry in VoiceCatalog.All) Tests.Assert(resources.Remove("audio." + entry.Id + ".wav"), "Missing embedded audio");
                Tests.Assert(resources.Count == 0, "Uncatalogued audio or old medley still packaged");
            });
            check("Every automatic scene has an enabled standalone choice", delegate
            {
                VoiceRotation rotation = new VoiceRotation();
                foreach (string scene in new string[] { "startup", "talent", "score", "swish", "streak", "miss", "tap", "hit", "heavy", "combo" })
                    Tests.Assert(rotation.Pick(scene, new Preferences(), new Random(1)) != null, "Silent scene " + scene);
            });
        }
        internal static void Desktop(ToyApplication app, List<string> results)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Type type = typeof(ToyApplication);
            MethodInfo tick = type.GetMethod("TickPrograms", flags);
            MethodInfo basket = type.GetMethod("OnBasket", flags);
            FieldInfo pending = type.GetField("startupPending", flags);
            FieldInfo until = type.GetField("talentUntil", flags);
            FieldInfo started = type.GetField("talentStarted", flags);
            FieldInfo title = type.GetField("talentTitle", flags);
            app.SetHidden(false); app.Paused = false; app.Settings.Muted = false; app.Settings.VoiceEnabled = true;
            app.Settings.StartupTalent = true; app.Settings.ResultTalent = true;
            app.StopSound(); pending.SetValue(app, true); tick.Invoke(app, null);
            Tests.Assert(!(bool)pending.GetValue(app) && title.GetValue(app).ToString().Contains("两年半"), "Startup did not select introduction");
            double first = (double)until.GetValue(app); tick.Invoke(app, null);
            Tests.Assert((double)until.GetValue(app) == first, "Startup repeated on next tick");
            Tests.Assert(Math.Abs(first - (double)started.GetValue(app) - app.VoiceDuration("practice")) < .02, "Opening animation padded or shortened");
            results.Add("PASS  Opening introduction starts once per launch and runs for its real clip duration");
            basket.Invoke(app, new object[] { true });
            Tests.Assert(app.PendingReactions == 1 && (double)until.GetValue(app) == first, "Busy basket lost or lengthened current performance");
            app.Shots.Begin(0, 36, app.Target.RimY); app.Shots.Miss();
            Tests.Assert(app.PendingReactions == 2 && (double)until.GetValue(app) == first, "Miss lost or lengthened current performance");
            results.Add("PASS  Every basket and first miss request talent even while the opening is playing");
            app.StopSound();
            Tests.Assert(app.PendingReactions == 0 && (double)until.GetValue(app) == 0, "Stop did not cancel talent");
            app.PerformTalent();
            VoiceGate gate = (VoiceGate)type.GetField("testVoiceGate", flags).GetValue(app);
            Tests.Assert(gate.PlayingUntil > 0 && app.PendingReactions == 0, "One interaction queued extra clips");
            double singleUntil = (double)until.GetValue(app);
            gate.Stop(); tick.Invoke(app, null);
            Tests.Assert(gate.PlayingUntil == 0 && (double)until.GetValue(app) == singleUntil, "One interaction auto-started a second clip");
            results.Add("PASS  A single talent interaction plays exactly one clip with no automatic follow-up");
            app.StopSound();
            app.Settings.Muted = true; basket.Invoke(app, new object[] { false });
            Tests.Assert(app.PendingReactions == 0 && (double)until.GetValue(app) > 0, "Muted result lost visual performance or queued speech");
            string silentTitle = title.GetValue(app).ToString();
            VoiceEntry silentEntry = Array.Find(VoiceCatalog.All, delegate(VoiceEntry entry) { return entry.Title == silentTitle; });
            Tests.Assert(silentEntry != null && Math.Abs((double)until.GetValue(app) - (double)started.GetValue(app) - app.VoiceDuration(silentEntry.Id)) < .02, "Muted animation used artificial duration");
            app.SetHidden(true);
            Tests.Assert(app.PendingReactions == 0 && (double)until.GetValue(app) == 0, "Hide did not clear performance");
            results.Add("PASS  Muted results animate silently and hiding clears both performance and queued voices");
        }
    }
}
