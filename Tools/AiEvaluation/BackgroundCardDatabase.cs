using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using YGOPortable.Core;

namespace YGOPortable.Editor
{
    // The normal loader uses Unity's JsonUtility. Hydrate the same lookup data in the console host.
    internal static class BackgroundCardDatabase
    {
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        internal static void Load(string assets)
        {
            var all = JsonSerializer.Deserialize<CardKrWrapper>(File.ReadAllText(Path.Combine(assets, "cards_kr.json")),
                new JsonSerializerOptions { IncludeFields = true }).cards.ToList();
            var byCode = all.Where(card => card.code != 0).ToDictionary(card => card.code);
            typeof(CardDatabase).GetField("_allCards", PrivateStatic).SetValue(null, all);
            typeof(CardDatabase).GetField("_byCode", PrivateStatic).SetValue(null, byCode);

            using (var properties = new BinaryReader(File.OpenRead(Path.Combine(assets, "cards_prop.bin"))))
            {
                properties.BaseStream.Position = 8;
                uint count = properties.ReadUInt32();
                if (properties.BaseStream.Length != 12L + count * 64L)
                    throw new InvalidDataException("Unexpected native card property format.");
                for (int index = 0; index < count; index++)
                {
                    properties.BaseStream.Position = 12L + index * 64L;
                    uint code = properties.ReadUInt32();
                    properties.BaseStream.Position += 44;
                    ulong sets = properties.ReadUInt64();
                    if (byCode.TryGetValue(code, out var card)) card.setcode = sets;
                }
            }
            foreach (string method in new[] { "LoadDeckEffectCategories", "LoadDuelEffectLabels" })
                typeof(CardDatabase).GetMethod(method, PrivateStatic).Invoke(null, new object[] { assets });
            typeof(CardDatabase).GetMethod("IndexDeckPrintings", PrivateStatic).Invoke(null, null);
        }
    }
}
