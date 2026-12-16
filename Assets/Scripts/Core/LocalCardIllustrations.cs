using UnityEngine;

namespace YGOPortable.Core
{
    // Original illustrations for printings with no decodable local art. No rules aliases.
    internal static class LocalCardIllustrations
    {
        private const int TokenTile = 35;
        private static readonly Sprite[] Tiles = new Sprite[36];

        private static int Tile(uint code) => code switch
        {
            46985799 => 0,
            58083496 => 1,
            51083544 => 2,
            85482105 => 3,
            79621896 => 4,
            15725501 => 5,
            11876803 => 6,
            28904860 => 9,
            42410161 => 10,
            55393975 => 11,
            81797573 => 12,
            54171327 => 13,
            17782288 => 14,
            80565021 => 15,
            24056179 => 16,
            212652 => 17,
            15415552 => 18,
            17350692 => 19,
            18905769 => 20,
            19438484 => 21,
            20240828 => 22,
            42026772 => 23,
            43632709 => 24,
            44857722 => 25,
            92447211 => 26,
            42232157 => 27,
            48128081 => 28,
            54577949 or 54577951 => 29,
            68811206 => 30,
            73320394 => 31,
            81965543 => 32,
            89027418 => 33,
            99267151 => 34,
            _ => ((CardDatabase.Get(code)?.type ?? 0) & YgoConstants.TYPE_TOKEN) != 0 ? TokenTile : -1,
        };

        internal static Sprite Get(uint code)
        {
            int tile = Tile(code);
            if (tile < 0) return null;
            if (Tiles[tile] != null) return Tiles[tile];

            var texture = Resources.Load<Texture2D>("Duel/LocalMotifs" + tile / 9);
            if (texture == null) return null;
            float cell = texture.width / 3f;
            // Inset the UVs so bilinear filtering at thumbnail sizes doesn't pick up a neighbour.
            float inset = cell * .018f;
            var rect = new Rect(tile % 3 * cell + inset, (2 - tile % 9 / 3) * cell + inset,
                cell - 2 * inset, cell - 2 * inset);
            var sprite = Sprite.Create(texture, rect, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
            sprite.name = "LocalIllustration-" + tile;
            return Tiles[tile] = sprite;
        }

        internal static bool IsToken(Sprite sprite) => sprite != null && sprite == Tiles[TokenTile];

        internal static void Shutdown()
        {
            // The atlas is a shared Unity resource. Only the runtime sprites belong to us.
            for (int i = 0; i < Tiles.Length; i++)
            {
                if (Tiles[i] == null) continue;
                if (Application.isPlaying) Object.Destroy(Tiles[i]);
                else Object.DestroyImmediate(Tiles[i]);
                Tiles[i] = null;
            }
        }
    }
}
