using System.Collections.Generic;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    internal static class Art02
    {
        private static readonly Dictionary<string, Sprite> Assets = new Dictionary<string, Sprite>();
        internal static Sprite Get(string id)
        {
            if (!Assets.TryGetValue(id, out Sprite sprite) || !sprite)
            {
                sprite = id.StartsWith("M1_", System.StringComparison.Ordinal)
                    ? Resources.Load<Sprite>("Art/Sliced/M1/" + id)
                    : Resources.Load<Sprite>("Art/Sliced/V05/" + id) ?? Resources.Load<Sprite>("Art/Sliced/V04/" + id) ?? Resources.Load<Sprite>("Art/Sliced/V02/" + id) ?? Resources.Load<Sprite>("Art/Sliced/V03/" + id);
                if (!sprite) throw new System.InvalidOperationException("Missing sprite: " + id);
                Assets[id] = sprite;
            }
            return sprite;
        }
        internal static Texture2D Tex(string id) => Get(id).texture;
    }
}
