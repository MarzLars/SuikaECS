using UnityEngine;
using UnityEngine.UIElements;
using static Suika.UI.VaultTheme;

namespace Suika.UI
{
    internal sealed partial class VaultView
    {
        // One shared animated atlas per active finish, regardless of pile size.
        readonly RenderTexture[] finishes = new RenderTexture[2];
        readonly int[] paintedFrame = { -1, -1 };
        Material foil;

        RenderTexture Finish(byte depth) {
            if (depth < 2) return null;
            int index = depth >= 3 ? 1 : 0;
            if (!foil) {
                var shader = Resources.Load<Shader>("StreetFoil");
                if (!shader || !shader.isSupported) return null;
                foil = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (!finishes[index])
                finishes[index] = new RenderTexture(768, 512, 0) {
                    name = index == 0 ? "Chrome" : "Prism",
                    hideFlags = HideFlags.HideAndDontSave
                };
            if (paintedFrame[index] != Time.frameCount) {
                foil.SetFloat("_Clock", Time.unscaledTime * 1.5f);
                foil.SetFloat("_Tilt", (aimX - Width / 2) / 180f);
                foil.SetFloat("_Prism", index);
                var previous = RenderTexture.active;
                Graphics.Blit(atlas, finishes[index], foil);
                RenderTexture.active = previous;
                paintedFrame[index] = Time.frameCount;
            }
            return finishes[index];
        }

        void ReleaseFoil() {
            for (int i = 0; i < finishes.Length; i++) {
                if (finishes[i]) Object.Destroy(finishes[i]);
                finishes[i] = null;
                paintedFrame[i] = -1;
            }
            if (foil) Object.Destroy(foil);
            foil = null;
        }
    }
}
