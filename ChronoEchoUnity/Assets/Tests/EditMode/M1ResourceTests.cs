#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace ChronoEcho.Tests
{
    public class M1ResourceTests
    {
        [Test]
        public void SheetsResolveByGameplayName()
        {
            const string ids = "Zhou0 Zhou1 Zhou2 Zhou3 Archon0 Archon1 Archon2 Archon3 " +
                "Kettle Asui Chen Gu Xiaozhou Elder Basket Tube Gear PipeOff PipeOn RedPipe Lamp " +
                "Zipline Shaft Cage Bridge Valve Gate Dam Socket Letter Archive";
            foreach (var id in ids.Split(' '))
            {
                var sprite = Resources.Load<Sprite>("Art/Sliced/M1/M1_" + id);
                Assert.IsNotNull(sprite, id);
                Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, id);
                if (id.StartsWith("Zhou") || id.StartsWith("Archon"))
                    Assert.AreEqual(new Vector2(680, 765), sprite.rect.size, id);
                if (id.StartsWith("Pipe") || id == "RedPipe")
                    Assert.AreEqual(new Vector2(512, 243), sprite.rect.size, id);
            }
        }

        [TestCase("Prologue_Kettle99")]
        [TestCase("Knight_TwelveLamps")]
        public void MusicImportsInStereo(string name)
        {
            var clip = Resources.Load<AudioClip>("Audio/BGM/" + name);
            Assert.IsNotNull(clip);
            Assert.AreEqual(2, clip.channels);
            Assert.That(clip.length, Is.InRange(99f, 101f));
        }
    }
}
#endif
