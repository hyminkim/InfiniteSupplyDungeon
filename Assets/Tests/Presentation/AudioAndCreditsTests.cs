using System.Linq;
using InfiniteSupplyDungeon.Presentation.Audio;
using InfiniteSupplyDungeon.Presentation.MobileUI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InfiniteSupplyDungeon.Tests.Presentation
{
    // 빌더가 만든 소리 표·씬 목록이 코드 상수와 맞는지 본다. 어긋나면 ISD/Audio/Build Sound Table, ISD/Build Title and Loading Scenes 를 실행하세요.
    public class AudioAndCreditsTests
    {
        [Test]
        public void SoundTable_HasEveryKeyWithAtLeastOneClip()
        {
            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(SoundTable.AssetPath);
            Assert.IsNotNull(table, "SoundTable 이 없다. ISD/Audio/Build Sound Table 을 실행하세요.");
            foreach (var key in SoundKeys.All)
            {
                var entry = table.Find(key);
                Assert.IsNotNull(entry, $"SoundTable 에 '{key}' 항목이 없다.");
                Assert.IsNotNull(entry.clips, key);
                Assert.IsTrue(entry.clips.Length >= 1 && entry.clips.All(c => c != null), $"'{key}' 의 클립이 비었거나 null 이 섞였다.");
            }
        }

        [Test]
        public void SoundTable_ShopMusicHasTwoTracksForDayAlternation()
        {
            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(SoundTable.AssetPath);
            Assert.AreEqual(2, table.Find(SoundKeys.BgmShop).clips.Length);
        }

        [Test]
        public void SoundTable_IsReachableThroughResources()
        {
            Assert.IsNotNull(Resources.Load<SoundTable>(SoundTable.ResourceName));
        }

        [Test]
        public void SoundKeys_AreUnique()
        {
            Assert.AreEqual(SoundKeys.All.Length, SoundKeys.All.Distinct().Count());
        }

        [Test]
        public void BackgroundMusicClips_AreStreamedVorbis()
        {
            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(SoundTable.AssetPath);
            foreach (var key in new[] { SoundKeys.BgmTitle, SoundKeys.BgmShop, SoundKeys.BgmNight })
                foreach (var clip in table.Find(key).clips)
                {
                    var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                    Assert.AreEqual(AudioClipLoadType.Streaming, importer.defaultSampleSettings.loadType, clip.name);
                    Assert.AreEqual(AudioCompressionFormat.Vorbis, importer.defaultSampleSettings.compressionFormat, clip.name);
                }
        }

        [Test]
        public void CreditsText_CitesPlayOnLoopAndTheCcByLink()
        {
            StringAssert.Contains("PlayOnLoop.com", CreditsContent.Text);
            StringAssert.Contains("https://creativecommons.org/licenses/by/4.0/", CreditsContent.Text);
        }

        [Test]
        public void BuildSettings_ContainsTitleLoadingGameCredits()
        {
            var names = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path))
                .ToList();
            foreach (var scene in new[] { SceneNames.Title, SceneNames.Loading, SceneNames.Game, SceneNames.Credits })
                CollectionAssert.Contains(names, scene);
            Assert.Less(names.IndexOf(SceneNames.Game), names.IndexOf(SceneNames.Credits));
        }
    }
}
