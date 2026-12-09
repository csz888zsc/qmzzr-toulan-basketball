using System;
using System.Collections.Generic;

namespace KunBounce
{
    internal sealed class ReactionRequest
    {
        internal string Scene;
        internal bool Performance;
        internal int Priority;
        internal double Expires;
    }
    internal sealed class ReactionQueue
    {
        private readonly List<ReactionRequest> pending = new List<ReactionRequest>();
        internal int Count { get { return pending.Count; } }
        internal void Add(string scene, bool performance, int priority, double now)
        {
            pending.RemoveAll(delegate(ReactionRequest request) { return request.Expires < now || request.Scene == scene; });
            if (pending.Count >= 3)
            {
                int lowest = 0;
                for (int index = 1; index < pending.Count; index++) if (pending[index].Priority < pending[lowest].Priority) lowest = index;
                if (pending[lowest].Priority > priority) return;
                pending.RemoveAt(lowest);
            }
            pending.Add(new ReactionRequest { Scene = scene, Performance = performance, Priority = priority, Expires = now + (performance ? 30 : 4) });
        }
        internal ReactionRequest Take(double now)
        {
            pending.RemoveAll(delegate(ReactionRequest request) { return request.Expires < now; });
            if (pending.Count == 0) return null;
            int highest = 0;
            for (int index = 1; index < pending.Count; index++) if (pending[index].Priority > pending[highest].Priority) highest = index;
            ReactionRequest next = pending[highest]; pending.RemoveAt(highest); return next;
        }
        internal void Clear() { pending.Clear(); }
    }
    internal sealed class VoiceRotation
    {
        private readonly Dictionary<string, int> plays = new Dictionary<string, int>();
        private string last = "";
        internal void Mark(string id)
        {
            int count; plays.TryGetValue(id, out count); plays[id] = count + 1; last = id;
        }
        internal VoiceEntry Pick(string scene, Preferences settings, Random random)
        {
            List<VoiceEntry> candidates = new List<VoiceEntry>(); int least = int.MaxValue;
            foreach (VoiceEntry entry in VoiceCatalog.All)
            {
                if (!entry.Scenes.Contains("|" + scene + "|") || settings.DisabledVoices.Contains(entry.Id)) continue;
                int count; plays.TryGetValue(entry.Id, out count);
                if (count < least) { candidates.Clear(); least = count; }
                if (count == least) candidates.Add(entry);
            }
            if (candidates.Count > 1) candidates.RemoveAll(delegate(VoiceEntry entry) { return entry.Id == last; });
            if (candidates.Count == 0) return null;
            List<VoiceEntry> favorites = candidates.FindAll(delegate(VoiceEntry entry) { return settings.FavoriteVoices.Contains(entry.Id); });
            if (favorites.Count > 0) candidates = favorites;
            return candidates[random.Next(candidates.Count)];
        }
    }
}
