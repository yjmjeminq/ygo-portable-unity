using System.Collections.Generic;
using UnityEngine;

namespace YGOPortable.Core
{
    // Original illustrations for printings with no decodable local art. No rules aliases.
    internal static class LocalCardIllustrations
    {
        private const int TokenTile = 35;
        private const int TokenStart = 36, SmallSheetStart = TokenStart + 3 * 16, IdentityTile = SmallSheetStart + 17;
        private static readonly Sprite[] Tiles = new Sprite[IdentityTile + 1];
        private static readonly HashSet<Sprite> TokenSprites = new();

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

            // The source spell or monster has its own artwork. These are the IDs of its tokens.
            // TokenMotifs0
            3129134 => TokenStart + 0,
            7610395 => TokenStart + 1,
            8025951 => TokenStart + 2,
            11738490 => TokenStart + 3,
            14957441 => TokenStart + 4,
            15590356 => TokenStart + 5,
            18494512 => TokenStart + 6,
            18905770 => TokenStart + 7,
            19280590 => TokenStart + 8,
            22411610 => TokenStart + 9,
            22712878 => TokenStart + 10,
            23837055 => TokenStart + 11,
            25419324 => TokenStart + 12,
            26364382 => TokenStart + 13,
            27882994 => TokenStart + 14,
            30327675 => TokenStart + 15,
            // TokenMotifs1
            30327676 => TokenStart + 16,
            30765616 => TokenStart + 17,
            31600514 => TokenStart + 18,
            32335698 => TokenStart + 19,
            33676147 => TokenStart + 20,
            34479659 => TokenStart + 21,
            35167376 => TokenStart + 22,
            35263181 => TokenStart + 23,
            35552986 => TokenStart + 24,
            35834120 => TokenStart + 25,
            36629636 => TokenStart + 26,
            37654624 => TokenStart + 27,
            40551411 => TokenStart + 28,
            42427231 => TokenStart + 29,
            44092305 => TokenStart + 30,
            44308318 => TokenStart + 31,
            // TokenMotifs2
            48228391 => TokenStart + 32,
            51611042 => TokenStart + 33,
            52768391 => TokenStart + 34,
            52782440 => TokenStart + 35,
            53545927 => TokenStart + 36,
            53770667 => TokenStart + 37,
            54577950 => TokenStart + 38,
            58371672 => TokenStart + 39,
            58809686 => TokenStart + 40,
            59900656 => TokenStart + 41,
            60025884 => TokenStart + 42,
            60203671 => TokenStart + 43,
            60514626 => TokenStart + 44,
            63184228 => TokenStart + 45,
            64213018 => TokenStart + 46,
            64583601 => TokenStart + 47,
            // TokenMotifs3
            69550260 => TokenStart + 48,
            70465811 => TokenStart + 49,
            71771005 => TokenStart + 50,
            71939276 => TokenStart + 51,
            74659583 => TokenStart + 52,
            77435269 => TokenStart + 53,
            81767889 => TokenStart + 54,
            82255873 => TokenStart + 55,
            84031360 => TokenStart + 56,
            // TokenMotifs4
            85969518 => TokenStart + 57,
            87669905 => TokenStart + 58,
            88477150 => TokenStart + 59,
            89027419 => TokenStart + 60,
            92907249 => TokenStart + 61,
            94384775 => TokenStart + 62,
            94384776 => TokenStart + 63,
            98875864 => TokenStart + 64,
            10000110 or 10000120 => IdentityTile,
            _ => ((CardDatabase.Get(code)?.type ?? 0) & YgoConstants.TYPE_TOKEN) != 0 ? TokenTile : -1,
        };

        internal static Sprite Get(uint code) => GetTile(Tile(code));

        private static Sprite GetTile(int tile)
        {
            if (tile < 0) return null;
            if (Tiles[tile] != null) return Tiles[tile];

            bool dedicated = tile >= TokenStart;
            int size = dedicated && tile < SmallSheetStart ? 4 : 3;
            int index = !dedicated ? tile : tile < SmallSheetStart ? tile - TokenStart : tile - SmallSheetStart;
            int page = index / (size * size) + (tile >= SmallSheetStart ? 3 : 0);
            string prefix = dedicated ? "Duel/TokenMotifs" : "Duel/LocalMotifs";
            var texture = Resources.Load<Texture2D>(prefix + page);
            if (texture == null) return dedicated ? GetTile(TokenTile) : null;
            float cell = texture.width / (float)size;
            // Inset the UVs so bilinear filtering at thumbnail sizes doesn't pick up a neighbour.
            float inset = cell * .018f;
            var rect = new Rect(index % size * cell + inset, (size - 1 - index / size % size) * cell + inset,
                cell - 2 * inset, cell - 2 * inset);
            var sprite = Sprite.Create(texture, rect, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
            sprite.name = "LocalIllustration-" + tile;
            if (tile >= TokenTile) TokenSprites.Add(sprite);
            return Tiles[tile] = sprite;
        }

        internal static bool IsToken(Sprite sprite) => sprite != null && TokenSprites.Contains(sprite);
        internal static bool IsSharedToken(Sprite sprite) => sprite != null &&
            (sprite == Tiles[TokenTile] || sprite == Tiles[IdentityTile]);

        internal static void Shutdown()
        {
            TokenSprites.Clear();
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
