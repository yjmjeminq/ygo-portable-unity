using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YGOPortable.Core;

namespace YGOPortable.UI
{
    public class TitleAndMenuUI
    {
        public GameObject TitleRoot { get; private set; }
        public GameObject MenuRoot { get; private set; }
        public GameObject SettingsRoot { get; private set; }

        private readonly GameAppController _app;
        private CanvasGroup _menuControls;
        private CanvasGroup _titleControls;
        private CanvasGroup _settingsControls;
        private Button _freeDuelButton;
        private Button _rankedButton;
        private GameObject _championBadge;
        private Button _gxRpgWorldButton;
        private Button _deckEditorButton;
        private Button _shopButton;
        private Button _codexButton;
        private Text _shopBalance;
        private RectTransform _shopCardBacks;
        private static Sprite _gxAtlasPreview;
        private Button _settingsOpenButton;
        private Button _settingsCloseButton;
        private readonly Button[] _summonButtons = new Button[3];
        private Text _summonHint;
        private Text _duelArtStatus;
        private Text _duelArtToast;
        private Text _duelArtHint;
        private Action _refreshOptions;
        private Coroutine _duelArtToastTimer;
        private bool _importingDuelVisuals;
        private GameObject _settingsPanel;

        private readonly bool _mobile;
        public TitleAndMenuUI(GameAppController app, Transform canvasParent, bool? mobile = null)
        {
            _app = app;
            _mobile = mobile ?? Application.isMobilePlatform;
            BuildTitleScreen(canvasParent);
            BuildMainMenuScreen(canvasParent);
            BuildSettingsOverlay(canvasParent);
        }

        internal void OpenSettings()
        {
            _menuControls.interactable = false;
            RefreshSummonControls();
            RefreshDuelArtStatus();
            _refreshOptions?.Invoke();
            _duelArtToast.gameObject.SetActive(false);
            _duelArtHint.enabled = true;
            SettingsRoot.SetActive(true);
            UiEntranceMotion.Play(_settingsPanel, .57f);
            EventSystem.current?.SetSelectedGameObject(_settingsCloseButton.gameObject);
        }

        internal void CloseSettings(bool restoreFocus = true)
        {
            if (SettingsRoot == null || _importingDuelVisuals) return;
            SettingsRoot.SetActive(false);
            _menuControls.interactable = true;
            if (restoreFocus && _settingsOpenButton != null)
                EventSystem.current?.SetSelectedGameObject(_settingsOpenButton.gameObject);
        }

        internal void SetSaveSyncOpen(bool open)
        {
            _titleControls.interactable = !open;
            if (_settingsControls != null) _settingsControls.interactable = !open && !_importingDuelVisuals;
            _menuControls.interactable = !open && SettingsRoot?.activeSelf != true;
        }

        internal void RefreshWallet()
        {
            if (_shopBalance != null) _shopBalance.text = $"보유 {CollectionProgress.Balance:N0} DP";
            if (_championBadge != null) _championBadge.SetActive(CollectionProgress.IsRankedChampion);
        }

        internal void FocusMainMenu(AppScreen previousScreen)
        {
            RefreshWallet();
            var selected = previousScreen switch
            {
                AppScreen.CardShop => _shopButton,
                AppScreen.DeckEditor => _deckEditorButton,
                AppScreen.StoryMode or AppScreen.TagForceWorld or AppScreen.Campaigns or AppScreen.BeyondDestiny => _gxRpgWorldButton,
                AppScreen.ArchetypeCodex => _codexButton,
                AppScreen.Ranked => _rankedButton,
                _ => _freeDuelButton,
            };
            EventSystem.current?.SetSelectedGameObject((selected ?? _freeDuelButton).gameObject);
        }

        private void BuildTitleScreen(Transform parent)
        {
            var root = DuelUiKit.FillRect("Screen_Title", parent);
            TitleRoot = root.gameObject;
            _titleControls = TitleRoot.AddComponent<CanvasGroup>();
            AddTitleBackground(root);

            var content = _mobile ? MobileSafeArea.Create(root) : root;
            DuelMenuArt.Add(DuelUiKit.CreateRect("Orbit", content, new Vector2(.15f, .04f),
                new Vector2(.85f, .96f), Vector2.zero, Vector2.zero), DuelMenuArt.Motif.Orbit, Color.white);
            var logo = DuelUiKit.CreateRect("Logo", content, new Vector2(.22f, .383f), new Vector2(.78f, .765f),
                Vector2.zero, Vector2.zero);
            AddLogo(logo);
            var start = DuelUiKit.CreateRect("Start", content, new Vector2(.375f, _mobile ? .18f : .205f),
                new Vector2(.625f, _mobile ? .307f : .292f), Vector2.zero, Vector2.zero);
            var enter = DuelUiKit.CreateButton(start, "Button", "게임 시작",
                () => _app.ShowScreen(AppScreen.MainMenu), 26);
            DuelUiChrome.ApplyConfirm(enter);
            var label = enter.GetComponentInChildren<Text>();
            RpgUiStyle.Display(label);
            label.color = DeckEditorStyle.Ink;
            DuelUiChrome.AnimateMenuButton(enter);
            if (GameAppController.OtherModesEnabled)
            {
                var cloud = DuelUiKit.CreateRect("CloudSave", content, new Vector2(.72f, .078f),
                    new Vector2(.91f, .148f), Vector2.zero, Vector2.zero);
                DuelUiKit.CreateButton(cloud, "Button", "클라우드 저장", _app.OpenSaveSync, 19);
            }
        }

        private void BuildMainMenuScreen(Transform parent)
        {
            var root = DuelUiKit.FillRect("Screen_MainMenu", parent);
            MenuRoot = root.gameObject;
            _menuControls = MenuRoot.AddComponent<CanvasGroup>();
            AddTitleBackground(root);
            var content = _mobile ? MobileSafeArea.Create(root) : root;

            var logo = DuelUiKit.CreateRect("Logo", content, new Vector2(.115f, .701f), new Vector2(.452f, .937f),
                Vector2.zero, Vector2.zero);
            AddLogo(logo);
            if (!GameAppController.OtherModesEnabled)
            {
                DuelMenuArt.Add(DuelUiKit.CreateRect("CardFan", content, new Vector2(.478f, .058f),
                    new Vector2(.984f, .942f), Vector2.zero, Vector2.zero), DuelMenuArt.Motif.Cards, Color.white);
                var freeMenu = DuelUiKit.CreateRect("Menu", content, new Vector2(.086f, _mobile ? .042f : .147f),
                    new Vector2(.464f, .664f), Vector2.zero, Vector2.zero);
                _freeDuelButton = Command("FreeDuel", "프리 듀얼", .77f, DuelMenuArt.Motif.Duel,
                    () => _app.ShowScreen(AppScreen.OpponentSelect), true);
                _deckEditorButton = Command("DeckEditor", "덱 편집", .51f, DuelMenuArt.Motif.Deck,
                    () => _app.ShowScreen(AppScreen.DeckEditor));
                _settingsOpenButton = Command("Settings", "환경 설정", .278f, DuelMenuArt.Motif.Settings, OpenSettings);
                Command("ReturnToTitle", "타이틀로 돌아가기", .046f, DuelMenuArt.Motif.Back,
                    () => _app.ShowScreen(AppScreen.Title));
                return;

                Button Command(string name, string text, float y, DuelMenuArt.Motif motif, Action action, bool primary = false)
                {
                    var slot = DuelUiKit.CreateRect(name, freeMenu, new Vector2(0, y),
                        new Vector2(1, y + (primary ? .23f : .194f)), Vector2.zero, Vector2.zero);
                    var key = DuelUiKit.CreateButton(slot, "Button", text, action, primary ? 31 : 26);
                    var label = key.GetComponentInChildren<Text>();
                    if (primary)
                    {
                        DuelUiChrome.ApplyConfirm(key);
                        label.color = DeckEditorStyle.Ink;
                        RpgUiStyle.Display(label);
                    }
                    label.alignment = TextAnchor.MiddleLeft;
                    label.rectTransform.anchorMin = new Vector2(.186f, .07f);
                    label.rectTransform.anchorMax = new Vector2(.91f, .93f);
                    label.resizeTextForBestFit = true;
                    label.resizeTextMaxSize = label.fontSize;
                    label.resizeTextMinSize = 17;
                    Color tint = primary ? DeckEditorStyle.Ink : (Color)new Color32(133, 227, 234, 255);
                    var icon = DuelUiKit.CreateRect("Icon", key.transform, new Vector2(.036f, .21f),
                        new Vector2(.145f, .79f), Vector2.zero, Vector2.zero);
                    DuelMenuArt.Add(icon, motif, tint);
                    var next = DuelUiKit.CreateRect("Arrow", key.transform, new Vector2(.913f, .27f),
                        new Vector2(.957f, .73f), Vector2.zero, Vector2.zero);
                    DuelMenuArt.Add(next, DuelMenuArt.Motif.Next, tint);
                    DuelUiChrome.AnimateMenuButton(key);
                    return key;
                }
            }

            var menu = DuelUiKit.CreateMenuPanel(content, "Menu", new Vector2(.062f, .115f), new Vector2(.503f, .701f));
            RpgUiStyle.Panel(menu);
            int row = 0;
            Button AddRow(string name, string label, Action action, bool campaign = false) =>
                AddMenuEntry(menu, name, .835f - row++ * .126f, label, action, campaign);
            _gxRpgWorldButton = AddRow("GxRpgWorld", "스토리 RPG", () => _app.ShowScreen(AppScreen.Campaigns), campaign: true);
            _rankedButton = AddRow("Ranked", "랭크 매치", () => _app.ShowScreen(AppScreen.Ranked));
            _freeDuelButton = AddRow("FreeDuel", "프리 듀얼", () => _app.ShowScreen(AppScreen.OpponentSelect));
            _deckEditorButton = AddRow("DeckEditor", "덱 편집", () => _app.ShowScreen(AppScreen.DeckEditor));
            _codexButton = AddRow("ArchetypeCodex", "카드군 도감", () => _app.ShowScreen(AppScreen.ArchetypeCodex));
            _settingsOpenButton = AddRow("Settings", "환경 설정", OpenSettings);
            AddRow("ReturnToTitle", "타이틀로 돌아가기", () => _app.ShowScreen(AppScreen.Title));
            BuildGxPreview(content);
            BuildShopTile(content);
            _championBadge = OfflineRankedUI.AddChampionBadge(content, new Vector2(.726f, .908f), new Vector2(.971f, .966f));
            _championBadge.SetActive(false);
        }

        private static void BuildGxPreview(RectTransform content)
        {
            _gxAtlasPreview ??= TagForceWorldImages.Read(Path.Combine(Application.streamingAssetsPath,
                "TagForce", "UI", "GxChrome", "academy-preview.png"), readable: false);
            if (_gxAtlasPreview == null) return;
            var frame = DuelUiKit.CreateRect("GxPreview", content, new Vector2(.525f, .421f), new Vector2(.937f, .898f),
                Vector2.zero, Vector2.zero);
            RpgUiStyle.Panel(frame, gold: true);
            var art = DuelUiKit.FillRect("AcademyIsland", frame, 18f);
            DuelUiKit.AddImage(art.gameObject, _gxAtlasPreview, Color.white, true, false);
        }

        private void BuildShopTile(Transform root)
        {
            var tile = DuelUiKit.CreateMenuPanel(root, "ShopTile", new Vector2(.525f, .115f), new Vector2(.937f, .398f));
            RpgUiStyle.Panel(tile);
            var hitbox = DuelUiKit.FillRect("Button", tile, 7f);
            var target = DuelUiKit.AddImage(hitbox.gameObject, DuelUiKit.WhiteSprite, Color.clear);
            _shopButton = hitbox.gameObject.AddComponent<Button>();
            _shopButton.targetGraphic = target;
            _shopButton.transition = Selectable.Transition.None;
            _shopButton.onClick.AddListener(() =>
            {
                DuelAudio.PlayClick();
                _app.ShowScreen(AppScreen.CardShop);
            });
            var cardBack = CardArtLoader.GetCardBackSprite();
            _shopCardBacks = DuelUiKit.CreateRect("Cards", tile, new Vector2(.079f, .16f), new Vector2(.466f, .90f),
                Vector2.zero, Vector2.zero);
            void AddCard(float left, float right, float angle, Color tint)
            {
                var card = DuelUiKit.CreateRect("Card", _shopCardBacks, new Vector2(left, .02f), new Vector2(right, .98f),
                    Vector2.zero, Vector2.zero);
                card.localRotation = Quaternion.Euler(0f, 0f, angle);
                DuelUiKit.AddImage(card.gameObject, cardBack, tint, true, false);
            }
            if (cardBack != null)
            {
                var sideTint = new Color(.75f, .81f, .94f);
                AddCard(.09f, .525f, 13f, sideTint);
                AddCard(.475f, .91f, -13f, sideTint);
                AddCard(.2825f, .7175f, 0f, Color.white);
            }

            var wallet = DuelUiKit.CreateRect("Wallet", tile, new Vector2(.495f, .56f), new Vector2(.931f, .81f),
                Vector2.zero, Vector2.zero);
            _shopBalance = DuelUiKit.AddFittedText(wallet, "Text", "", 23, 14, TextAnchor.MiddleCenter,
                DuelUiKit.GoldAccent, FontStyle.Bold);

            RpgUiStyle.Type(_shopBalance, strong: true);
            var action = DuelUiKit.CreateRect("Action", tile, new Vector2(.495f, .205f), new Vector2(.931f, .51f),
                Vector2.zero, Vector2.zero);
            var actionImage = DuelUiKit.AddImage(action.gameObject, RpgUiStyle.ButtonSkin(primary: true), Color.white, false, false);
            actionImage.type = Image.Type.Sliced;
            var actionLabel = DuelUiKit.AddFittedText(action, "Label", "카드 상점", 27, 17, TextAnchor.MiddleCenter,
                DuelUiKit.TextPrimary, FontStyle.Normal);
            RpgUiStyle.Type(actionLabel, strong: true);
            MenuButtonMotion.Attach(_shopButton, actionLabel.rectTransform, RpgUiStyle.Cyan, surface: actionImage);
        }

        private static void AddTitleBackground(Transform root)
        {
            DuelUiKit.AddImage(DuelUiKit.FillRect("Backdrop", root).gameObject,
                DuelUiChrome.Backdrop, Color.white, false, false);
        }

        private static void AddLogo(RectTransform holder)
        {
            var logo = DuelVisualAssets.MasterDuelLogo;
            if (logo != null) DuelUiKit.AddImage(holder.gameObject, logo, Color.white, true, false);
            else DuelUiKit.AddFittedText(holder, "Title", "Yu-Gi-Oh!\nMASTER DUEL", 58, 21,
                TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
        }

        private static Button AddMenuEntry(Transform parent, string name, float y, string label, Action action,
            bool campaign, float height = .10f)
        {
            var row = DuelUiKit.CreateRect(name, parent, new Vector2(0.097f, y), new Vector2(0.91f, y + height),
                Vector2.zero, Vector2.zero);
            return DuelUiKit.CreateRpgButton(row, "Button", label, action, 25, primary: campaign, prominent: campaign);
        }

        private void BuildSettingsOverlay(Transform parent)
        {
            var bg = DuelUiKit.FillRect("Overlay_Settings", parent);
            SettingsRoot = bg.gameObject;
            _settingsControls = SettingsRoot.AddComponent<CanvasGroup>();
            DuelUiKit.AddImage(bg.gameObject, DuelUiKit.WhiteSprite, new Color(0f, 0f, 0f, 0.72f));

            var win = DuelUiKit.CreateMenuPanel(bg, "SettingsWin",
                new Vector2(.192f, .04f), new Vector2(.808f, .96f));
            if (_mobile) MobileSafeArea.Attach(win, Rect.MinMaxRect(.135f, .018f, .865f, .982f));
            _settingsPanel = win.gameObject;

            var hdr = DuelUiKit.CreateRect("Hdr", win,
                new Vector2(0f, .914f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            DuelUiKit.AddImage(hdr.gameObject, DuelUiChrome.Header, Color.white, false, false).type = Image.Type.Sliced;
            RpgUiStyle.Display(DuelUiKit.AddText(hdr, "T", "환경 설정", 28,
                TextAnchor.MiddleCenter, DuelUiKit.TextPrimary));

            // Seven equally spaced rows keep the complete control surface available on short screens.
            RectTransform Row(string name, int index)
            {
                float bottom = .012f + (6 - index) * .129f;
                return DuelUiKit.CreateRect(name, win, new Vector2(.065f, bottom),
                    new Vector2(.935f, bottom + .118f), Vector2.zero, Vector2.zero);
            }

            // Keep the value and the action in the same row, including non-default volumes.
            void Option(string name, string buttonName, int index, string title, Func<string> value, Func<string> action, Action change)
            {
                var row = Row(name, index);
                DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Title", row, Vector2.zero,
                    new Vector2(.34f, 1), Vector2.zero, Vector2.zero), "T", title, 20, 14,
                    TextAnchor.MiddleLeft, DuelUiKit.TextPrimary, FontStyle.Bold);
                var state = DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Value", row, new Vector2(.35f, 0),
                    new Vector2(.55f, 1), Vector2.zero, Vector2.zero), "L", value(), 21, 14,
                    TextAnchor.MiddleRight, DeckEditorStyle.Cyan, FontStyle.Bold);
                var slot = DuelUiKit.CreateRect(buttonName, row, new Vector2(.60f, 0),
                    Vector2.one, Vector2.zero, Vector2.zero);
                var button = DuelUiKit.CreateButton(slot, "B", action(), change, 19);
                var label = button.GetComponentInChildren<Text>();
                void Refresh()
                {
                    state.text = value();
                    label.text = action();
                }
                _refreshOptions += Refresh;
                button.onClick.AddListener(Refresh);
            }
            static string Volume(float volume) => volume >= .01f ? $"{Mathf.RoundToInt(volume * 100)}%" : "음소거";
            float lastSfx = .65f, lastBgm = .35f;
            Option("SfxRow", "BtnMute", 0, "효과음", () => Volume(DuelAudio.SfxVolume),
                () => DuelAudio.SfxVolume >= .01f ? "효과음 끄기" : "효과음 켜기", () =>
                {
                    if (DuelAudio.SfxVolume >= .01f) (lastSfx, DuelAudio.SfxVolume) = (DuelAudio.SfxVolume, 0f);
                    else DuelAudio.SfxVolume = lastSfx;
                });
            Option("BgmRow", "BtnBgm", 1, "배경 음악", () => Volume(DuelAudio.BgmVolume),
                () => DuelAudio.BgmVolume >= .01f ? "음악 끄기" : "음악 켜기", () =>
                {
                    if (DuelAudio.BgmVolume >= .01f) (lastBgm, DuelAudio.BgmVolume) = (DuelAudio.BgmVolume, 0f);
                    else DuelAudio.BgmVolume = lastBgm;
                    DuelAudio.UpdateBgmVolume();
                });
            Option("AiRow", "BtnSpd", 2, "AI 행동 간격", () => $"{_app.AiStepDelay:0.00}초",
                () => _app.AiStepDelay > .30f ? "빠르게" : "보통 속도로", () => _app.AiStepDelay = _app.AiStepDelay > .30f ? .15f : .45f);

            var replay = Row("PersonalReplay", 3);
            DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Label", replay,
                new Vector2(0f, .40f), new Vector2(.35f, 1f), Vector2.zero, Vector2.zero), "Text",
                "개인 대국 기록", 19, 13, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary, FontStyle.Bold);
            string ReplayState() => _app.PersonalReplayEnabled ? "켜짐" : "꺼짐";
            string ReplayAction() => _app.PersonalReplayEnabled ? "기록 끄기" : "기록 켜기";
            var replayLabel = DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Value", replay,
                new Vector2(.35f, .40f), new Vector2(.55f, 1f), Vector2.zero, Vector2.zero), "Text",
                ReplayState(), 19, 13, TextAnchor.MiddleRight, DeckEditorStyle.Cyan, FontStyle.Bold);
            DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Hint", replay,
                Vector2.zero, new Vector2(.59f, .42f), Vector2.zero, Vector2.zero), "Text",
                "다음 대국부터 이 기기에만 저장", 15, 11, TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            var replayButton = DuelUiKit.CreateButton(DuelUiKit.CreateRect("Toggle", replay,
                new Vector2(.60f, 0), Vector2.one, Vector2.zero, Vector2.zero), "Button",
                ReplayAction(), null, 18);
            replayButton.onClick.AddListener(() =>
            {
                _app.SetPersonalReplayEnabled(!_app.PersonalReplayEnabled);
                replayLabel.text = ReplayState();
                replayButton.GetComponentInChildren<Text>().text = ReplayAction();
            });

            var summon = Row("SummonPlayback", 4);
            DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Heading", summon,
                new Vector2(0f, .42f), new Vector2(.53f, 1f), Vector2.zero, Vector2.zero),
                "Text", "소환 연출", 20, 13, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary, FontStyle.Bold);
            _summonHint = DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Hint", summon,
                Vector2.zero, new Vector2(.53f, .44f), Vector2.zero, Vector2.zero),
                "Text", "", 15, 11, TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            for (int i = 0; i < _summonButtons.Length; i++)
            {
                var mode = (SummonPlayback)i;
                var slot = DuelUiKit.CreateRect(mode.ToString(), summon,
                    new Vector2(.54f + .156f * i, 0f), new Vector2(.688f + .156f * i, 1f),
                    Vector2.zero, Vector2.zero);
                _summonButtons[i] = DuelUiKit.CreateButton(slot, "Button", SummonModeLabel(mode), () =>
                {
                    _app.SetSummonMode(mode);
                    RefreshSummonControls();
                }, 18);
            }
            RefreshSummonControls();

            var artwork = Row("DuelArtwork", 5);
            var status = DuelUiKit.CreateRect("DuelArtworkStatus", artwork, new Vector2(0f, .53f), new Vector2(.59f, 1f),
                Vector2.zero, Vector2.zero);
            _duelArtStatus = DuelUiKit.AddFittedText(status, "Label", "", 17, 12, TextAnchor.MiddleLeft,
                DuelUiKit.TextPrimary, FontStyle.Bold);
            _duelArtStatus.supportRichText = true;
            var hint = DuelUiKit.CreateRect("DuelArtworkHelp", artwork, Vector2.zero, new Vector2(.59f, .53f),
                Vector2.zero, Vector2.zero);
            _duelArtHint = DuelUiKit.AddFittedText(hint, "Label", Application.platform == RuntimePlatform.IPhonePlayer
                ? "파일 앱 → 나의 iPhone → YGO Portable\nDuelVisuals 안에 cardart.pack 넣기"
                : "저장 폴더에 DuelVisuals를 넣은 뒤\n다시 불러오기를 누르세요.", 14, 11,
                TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            bool supportsZip = DuelVisualsZipPicker.Supported;
            var reload = DuelUiKit.CreateRect("ReloadDuelArtwork", artwork, new Vector2(.60f, 0),
                new Vector2(supportsZip ? .795f : 1f, 1f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(reload, "Button", "다시 불러오기", ReloadDuelArtwork, supportsZip ? 16 : 18);
            if (supportsZip)
            {
                var import = DuelUiKit.CreateRect("ImportDuelArtwork", artwork, new Vector2(.805f, 0),
                    Vector2.one, Vector2.zero, Vector2.zero);
                DuelUiKit.CreateButton(import, "Button", "ZIP 가져오기", () => _app.StartCoroutine(ImportDuelArtwork()), 16);
            }
            _duelArtToast = DuelUiKit.AddFittedText(hint, "Notice", "", 15, 11,
                TextAnchor.MiddleLeft, DuelUiKit.GoldAccent);
            _duelArtToast.gameObject.SetActive(false);
            RefreshDuelArtStatus();

            var info = DuelUiKit.CreateRect("Rule", win, new Vector2(.68f, .914f), new Vector2(.95f, 1f),
                Vector2.zero, Vector2.zero);
            DuelUiKit.AddFittedText(info, "Text", "신 마스터 룰 2020", 16, 12, TextAnchor.MiddleRight, DuelUiKit.TextMuted);
            bool showSync = GameAppController.OtherModesEnabled;
            if (showSync)
            {
                var cloud = DuelUiKit.CreateRect("CloudSave", win, new Vector2(.364f, .012f), new Vector2(.636f, .13f),
                    Vector2.zero, Vector2.zero);
                DuelUiKit.CreateButton(cloud, "Button", "클라우드 저장", _app.OpenSaveSync, 16);
            }

            var closeRt = DuelUiKit.CreateRect("Close", win, new Vector2(showSync ? .66f : .519f, .012f),
                new Vector2(.935f, .13f), Vector2.zero, Vector2.zero);
            _settingsCloseButton = DuelUiKit.CreateButton(closeRt, "BtnClose", "닫기", () => CloseSettings(), 20);
            DuelUiChrome.ApplyConfirm(_settingsCloseButton);
            _settingsCloseButton.GetComponentInChildren<Text>().color = DeckEditorStyle.Ink;
            var quitRt = DuelUiKit.CreateRect("Quit", win, new Vector2(.065f, .012f),
                new Vector2(showSync ? .34f : .481f, .13f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(quitRt, "BtnQuit", "게임 종료", () => Application.Quit(), 18);
            foreach (var key in win.GetComponentsInChildren<Button>(true))
                DuelUiChrome.AnimateMenuButton(key);

            SettingsRoot.SetActive(false);
        }

        internal static string SummonModeLabel(SummonPlayback mode) => mode switch
        {
            SummonPlayback.First => "처음만",
            SummonPlayback.Brief => "간략",
            _ => "전체"
        };

        private void RefreshSummonControls()
        {
            var mode = _app.SummonMode;
            for (int i = 0; i < _summonButtons.Length; i++)
            {
                var button = _summonButtons[i];
                DuelUiChrome.ApplyControl(button, button.image, i == (int)mode);
            }
            _summonHint.text = mode switch
            {
                SummonPlayback.First => "같은 카드는 각자 첫 소환만 전체 연출",
                SummonPlayback.Brief => "전체 화면 없이 바로 필드에 등장",
                _ => "매번 전체 연출 · 화면을 눌러 건너뛰기"
            };
        }

        private void RefreshDuelArtStatus()
        {
            if (!CardArtLoader.IsDuelArtActive)
                _duelArtStatus.text = "<color=#FFD187>카드 일러스트: 미연동</color>";
            else
            {
                string source = CardArtLoader.HasExternalDuelArt ? "별도 일러스트 팩" :
                    CardDataPack.Root != null ? "카드 데이터 ZIP" : "내장 팩";
                _duelArtStatus.text = $"<color=#65F5DC>카드 일러스트: " +
                    $"{source} ({CardArtLoader.ActiveDuelArtCount:N0}장 감지)</color>";
            }
        }

        private void ReloadDuelArtwork()
        {
            CardArtLoader.Reload();
            DuelVisualAssets.ReloadCutIns();
            if (_shopCardBacks != null)
            {
                var sleeve = CardArtLoader.GetCardBackSprite();
                foreach (Transform card in _shopCardBacks) card.GetComponent<Image>().sprite = sleeve;
            }
            RefreshDuelArtStatus();
            ShowDuelArtNotice(CardArtLoader.HasExternalDuelArt ? "일러스트를 다시 불러왔습니다."
                : CardDataPack.Root != null && CardArtLoader.IsDuelArtActive ? "카드 데이터 ZIP의 일러스트를 다시 불러왔습니다."
                : CardArtLoader.HasExternalDuelArtFile
                    ? "cardart.pack을 읽지 못했습니다."
                    : "DuelVisuals 안에 cardart.pack이 없습니다.");
        }

        private IEnumerator ImportDuelArtwork()
        {
            if (_importingDuelVisuals) yield break;
            _importingDuelVisuals = true;
            _settingsControls.interactable = false;
            ShowDuelArtNotice("ZIP을 가져오는 중입니다…", persistent: true);
            var import = DuelVisualsZipPicker.Import(CardArtLoader.LocalDuelVisualsPath);
            while (!import.IsCompleted) yield return null;
            _importingDuelVisuals = false;
            _settingsControls.interactable = true;

            if (import.IsFaulted)
            {
                Exception error = import.Exception.GetBaseException();
                Debug.LogWarning($"[DuelVisuals] ZIP import failed: {error.Message}");
                ShowDuelArtNotice(error is InvalidDataException ? error.Message
                    : "ZIP을 가져오지 못했습니다. 파일과 저장 공간을 확인하세요.", persistent: true);
            }
            else if (!import.IsCanceled && import.Result)
                ReloadDuelArtwork();
            else
                ShowDuelArtNotice("ZIP 선택을 취소했습니다.");
        }

        private void ShowDuelArtNotice(string message, bool persistent = false)
        {
            _duelArtHint.enabled = false;
            _duelArtToast.text = message;
            _duelArtToast.gameObject.SetActive(true);
            if (_duelArtToastTimer != null) _app.StopCoroutine(_duelArtToastTimer);
            _duelArtToastTimer = persistent ? null : _app.StartCoroutine(HideDuelArtToast());
        }

        private IEnumerator HideDuelArtToast()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            _duelArtToast.gameObject.SetActive(false);
            _duelArtHint.enabled = true;
            _duelArtToastTimer = null;
        }
    }
}
