using System;
using System.Collections.Generic;

namespace KunBounce
{
    internal sealed class VoiceEntry
    {
        internal readonly string Id, Title, Category, Scenes;
        internal VoiceEntry(string id, string title, string category, string scenes)
        { Id = id; Title = title; Category = category; Scenes = "|" + scenes + "|"; }
    }

    internal static class VoiceCatalog
    {
        internal static readonly VoiceEntry[] All = {
            new VoiceEntry("practice", "开场 · 两年半自我介绍", "自我介绍", "startup|talent"),
            new VoiceEntry("greeting", "全民制作人们大家好", "自我介绍", "tap|talent"),
            new VoiceEntry("turn", "到我了吗", "互动吐槽", "tap|hit|miss|talent"),
            new VoiceEntry("face", "即使打到了我的脸", "互动吐槽", "hit|heavy|combo|miss|talent"),
            new VoiceEntry("fun", "太好玩", "进球庆祝", "score|swish|streak|tap|talent"),
            new VoiceEntry("light", "你干嘛～", "互动吐槽", "hit|heavy|tap|miss|talent"),
            new VoiceEntry("combo", "你好烦～", "互动吐槽", "combo|miss|talent"),
            new VoiceEntry("ay", "哎哟", "互动吐槽", "hit|heavy|miss"),
            new VoiceEntry("aiya", "哎呀", "互动吐槽", "hit|heavy|miss"),
            new VoiceEntry("aa", "啊～", "互动吐槽", "heavy|combo"),
            new VoiceEntry("wzdsn", "哇，真的是你", "进球庆祝", "score|swish|streak|tap|talent"),
            new VoiceEntry("hahaha", "哈哈哈", "进球庆祝", "score|swish|streak|talent"),
            new VoiceEntry("hh", "哈哈", "进球庆祝", "score|miss"),
            new VoiceEntry("whaha", "哇呵呵", "进球庆祝", "swish|streak|talent"),
            new VoiceEntry("mck", "Music", "才艺表演", "tap|score|swish|streak|miss|talent")
        };
        internal static VoiceEntry Pick(string scene, Preferences settings, string last, Random random)
        {
            List<VoiceEntry> candidates = new List<VoiceEntry>(), favorites = new List<VoiceEntry>();
            foreach (VoiceEntry entry in All)
            {
                if (!entry.Scenes.Contains("|" + scene + "|") || settings.DisabledVoices.Contains(entry.Id) || entry.Id == last) continue;
                candidates.Add(entry);
                if (settings.FavoriteVoices.Contains(entry.Id)) favorites.Add(entry);
            }
            if (favorites.Count > 0) candidates = favorites;
            return candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
        }
    }
}
