using System;
using TMPro;
using UnityEngine;

namespace GuildyMcWarface.Sides
{
    // THE SIGN BESIDE A SIDE'S PORTAL (the owner, 2026-12-26: "need roads and signs for the portals"): the board and the letters of vanilla's own `sign` on two
    // of its poles, a PART of the gate's prefab. No Piece, no Sign, no ZNetView and no collider on it, so nobody can write on it, break it, take it or run
    // into it, and it needs no object of its own in the world. The words are worked out in each player's game from what the server told it (SideSign).
    //
    // Vanilla's sign (bundle c4210710): a board 1 x 0.5 x 0.1 m whose text faces its own forward (+Z): Canvas (world space, 1 x 0.5) / Text (TextMeshPro, 0.05).
    // The gate's front is +Z too (its Proximity point is 1.75 m that way), its frame reaches 2.1 m to each side.
    public class SideSignBoard : MonoBehaviour
    {
        internal const string BoardName = "GMW_Sign", NameText = "GMW_SignName", LineText = "GMW_SignLine", LightName = "GMW_SignLight";
        private const float Size = 3f;                                             // times vanilla's: 3 x 1.5 m
        private static readonly Vector3 Place = new Vector3(3.95f, 2.05f, 0.5f);     // beside the doorway, on the left of whoever comes from the front
        private const float TurnedIn = -20f;                                       // towards them

        private TMP_Text _name, _line;
        private Light _light;
        private string _shown;

        internal static void Build(ZNetScene zs, GameObject gate)
        {
            try
            {
                GameObject sign = zs.GetPrefab("sign"), pole = zs.GetPrefab("wood_pole2");
                if (!Kit.IsAlive(sign) || !Kit.IsAlive(pole)) { Plugin.Log.LogWarning("GuildyMcWarface: two sides: vanilla's sign or its pole was not found: the portals have no sign."); return; }
                var root = new GameObject(BoardName);
                root.transform.SetParent(gate.transform, false);
                root.transform.localPosition = Place;
                root.transform.localRotation = Quaternion.Euler(0f, TurnedIn, 0f);

                GameObject board = Bare(sign, root.transform);                       // the gate hangs on the inactive shelf: nothing wakes
                board.transform.localScale = new Vector3(Size, Size, 1.2f);
                Transform text = board.transform.Find("Canvas/Text");
                TMP_Text name = text != null ? text.GetComponent<TMP_Text>() : null;
                if (name == null) { Plugin.Log.LogWarning("GuildyMcWarface: two sides: vanilla's sign has no text any more: the portals have no sign."); UnityEngine.Object.DestroyImmediate(root); return; }
                TMP_Text line = UnityEngine.Object.Instantiate(text.gameObject, text.parent, false).GetComponent<TMP_Text>();
                Lay(name, NameText, 18.6f, 5.4f, 0.1f, 9f);
                Lay(line, LineText, 18.6f, 3.2f, -0.145f, 2.6f);

                Transform look = pole.transform.Find("New");
                if (look != null)
                    foreach (float x in new[] { -1.2f, 1.2f })
                    {
                        GameObject post = UnityEngine.Object.Instantiate(look.gameObject, root.transform, false);     // lies along its own X, so it is stood up as vanilla does
                        post.name = "GMW_SignPost";
                        post.transform.localPosition = new Vector3(x, -0.9f, -0.12f);
                        post.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        post.transform.localScale = new Vector3(3.5f, 0.2f, 0.2f);                                   // 0.6 m of it in the ground, for a slope
                    }
                // The portal's flames light the road, not a board that stands beside them: at night nobody could read it (pictures of 2026-12-26).
                var lamp = new GameObject(LightName);
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 0.55f, 1.7f);
                Light light = lamp.AddComponent<Light>();
                light.type = LightType.Point; light.range = 6.5f; light.intensity = 2.4f; light.shadows = LightShadows.None;
                foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                root.AddComponent<SideSignBoard>();
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: two sides: the portals' sign could not be built, they stand without: {ex.Message}"); }
        }

        /// <summary>The look of a vanilla piece and nothing of its works.</summary>
        private static GameObject Bare(GameObject prefab, Transform parent)
        {
            GameObject go = Instantiate(prefab, parent, false);
            go.name = "GMW_SignBoard";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (Type t in new[] { typeof(Sign), typeof(WearNTear), typeof(Piece), typeof(LODGroup) })
                foreach (Component c in go.GetComponents(t)) DestroyImmediate(c);
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>()) if (!(m is ZNetView)) DestroyImmediate(m);
            foreach (ZNetView v in go.GetComponents<ZNetView>()) DestroyImmediate(v);
            return go;
        }

        private static void Lay(TMP_Text t, string name, float width, float height, float y, float largest)
        {
            t.gameObject.name = name;
            t.rectTransform.sizeDelta = new Vector2(width, height);
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.5f;
            t.fontSizeMax = largest;
            t.alignment = TextAlignmentOptions.Center;
            t.richText = false;                                 // a guild's name is only ever its letters
            t.text = "";
        }

        /// <summary>
        /// Broad letters with a thin dark edge, to be read from the start of the road (15 to 25 m). An outline grows into the letter as much as out of it,
        /// and the game's rune letters are thin: at 0.22 it left nothing of the colour (pictures of 2026-12-26). So the letter is made thicker first.
        /// The material is this text's own copy: vanilla's signs keep theirs.
        /// </summary>
        private static void Letters(TMP_Text t)
        {
            t.fontStyle |= FontStyles.Bold;
            t.outlineColor = new Color32(20, 12, 6, 255);
            t.outlineWidth = 0.12f;
            Material m = t.fontMaterial;
            if (m != null && m.HasProperty(ShaderUtilities.ID_FaceDilate)) m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.3f);
            t.UpdateMeshPadding();
        }

        /// <summary>On a player's game, twice a second: writes only what changed.</summary>
        internal void Show(Side side, string hex)
        {
            string name = SideSign.Name(SidesClient.News, side), line = SidesClient.SignLine(side), now = name + "\n" + line + "\n" + hex;
            if (now == _shown) return;
            _shown = now;
            foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true)) { if (t.name == NameText) _name = t; else if (t.name == LineText) _line = t; }
            if (_name == null || _line == null) return;
            if (_light == null) _light = GetComponentInChildren<Light>(true);
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                _name.color = Color.Lerp(c, Color.white, 0.3f);
                if (_light != null) _light.color = Color.Lerp(c, Color.white, 0.6f);
            }
            _line.color = new Color(1f, 0.97f, 0.9f);
            foreach (TMP_Text t in new[] { _name, _line }) Letters(t);
            _name.text = name;
            _line.text = line;
        }
    }
}
