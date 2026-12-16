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
        private Coroutine _duelArtToastTimer;
        private bool _importingDuelVisuals;
        private GameObject _settingsPanel;

        public TitleAndMenuUI(GameAppController app, Transform canvasParent)
        {
            _app = app;
            BuildTitleScreen(canvasParent);
            BuildMainMenuScreen(canvasParent);
            BuildSettingsOverlay(canvasParent);
        }

        internal void OpenSettings()
        {
            _menuControls.interactable = false;
            RefreshSummonControls();
            RefreshDuelArtStatus();
            _duelArtToast.gameObject.SetActive(false);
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

            var logo = DuelUiKit.CreateRect("Logo", root, new Vector2(0.22f, 0.40f), new Vector2(0.78f, 0.83f),
                Vector2.zero, Vector2.zero);
            AddLogo(logo);
            var start = DuelUiKit.CreateRect("Start", root, new Vector2(0.375f, 0.205f),
                new Vector2(0.625f, 0.292f), Vector2.zero, Vector2.zero);
            MenuButtonMotion.Attach(DuelUiKit.CreateButton(start, "Button", "게임 시작",
                () => _app.ShowScreen(AppScreen.MainMenu), 25, true));
            if (GameAppController.OtherModesEnabled)
            {
                var cloud = DuelUiKit.CreateRect("CloudSave", root, new Vector2(.72f, .078f),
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
            var content = Application.isMobilePlatform ? MobileSafeArea.Create(root) : root;

            var logo = DuelUiKit.CreateRect("Logo", content, new Vector2(.115f, .701f), new Vector2(.452f, .937f),
                Vector2.zero, Vector2.zero);
            AddLogo(logo);
            if (!GameAppController.OtherModesEnabled)
            {
                var freeMenu = DuelUiKit.CreateMenuPanel(content, "Menu", new Vector2(.062f, .265f), new Vector2(.503f, .673f));
                RpgUiStyle.Panel(freeMenu);
                _freeDuelButton = AddMenuEntry(freeMenu, "FreeDuel", .74f, "프리 듀얼",
                    () => _app.ShowScreen(AppScreen.OpponentSelect), campaign: true, height: .17f);
                _deckEditorButton = AddMenuEntry(freeMenu, "DeckEditor", .525f, "덱 편집",
                    () => _app.ShowScreen(AppScreen.DeckEditor), campaign: false, height: .17f);
                _settingsOpenButton = AddMenuEntry(freeMenu, "Settings", .31f, "환경 설정",
                    OpenSettings, campaign: false, height: .17f);
                AddMenuEntry(freeMenu, "ReturnToTitle", .095f, "타이틀로 돌아가기",
                    () => _app.ShowScreen(AppScreen.Title), campaign: false, height: .17f);
                return;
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
                new Vector2(.205f, .055f), new Vector2(.795f, .945f));
            _settingsPanel = win.gameObject;

            var hdr = DuelUiKit.CreateRect("Hdr", win,
                new Vector2(0f, 0.87f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            DuelUiKit.AddImage(hdr.gameObject, DuelUiKit.WhiteSprite, DuelUiKit.PanelHeader);
            DuelUiKit.AddText(hdr, "T", "환경 설정", 22, TextAnchor.MiddleCenter, DuelUiKit.GoldAccent, FontStyle.Bold);

            // SFX Volume Row
            var row1 = DuelUiKit.CreateRect("SfxRow", win, new Vector2(.08f, .784f), new Vector2(.92f, .862f), Vector2.zero, Vector2.zero);
            var sfxLabel = DuelUiKit.AddText(row1, "L", "효과음 음량: 65%", 17, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary);
            var toggleSfx = DuelUiKit.CreateRect("BtnMute", row1, new Vector2(0.60f, 0.1f), new Vector2(1f, 0.9f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(toggleSfx, "B", "음소거 전환", () =>
            {
                DuelAudio.SfxVolume = DuelAudio.SfxVolume > 0.05f ? 0f : 0.65f;
                sfxLabel.text = DuelAudio.SfxVolume > 0.05f ? "효과음 음량: 65%" : "효과음 음량: 음소거 (0%)";
            }, 15);

            // BGM Volume Row
            var rowBgm = DuelUiKit.CreateRect("BgmRow", win, new Vector2(.08f, .696f), new Vector2(.92f, .774f), Vector2.zero, Vector2.zero);
            var bgmLabel = DuelUiKit.AddText(rowBgm, "L", "배경음악 음량: 35%", 17, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary);
            var toggleBgm = DuelUiKit.CreateRect("BtnBgm", rowBgm, new Vector2(0.60f, 0.1f), new Vector2(1f, 0.9f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(toggleBgm, "B", "음악 전환", () =>
            {
                DuelAudio.BgmVolume = DuelAudio.BgmVolume > 0.05f ? 0f : 0.35f;
                DuelAudio.UpdateBgmVolume();
                bgmLabel.text = DuelAudio.BgmVolume > 0.05f ? "배경음악 음량: 35%" : "배경음악: 음소거 (0%)";
            }, 15);

            // AI playback interval.
            var row2 = DuelUiKit.CreateRect("AiRow", win, new Vector2(.08f, .608f), new Vector2(.92f, .686f), Vector2.zero, Vector2.zero);
            var aiLbl = DuelUiKit.AddText(row2, "L", $"AI 행동 간격: {_app.AiStepDelay:0.00}초", 17, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary);
            var spdBtn = DuelUiKit.CreateRect("BtnSpd", row2, new Vector2(0.60f, 0.1f), new Vector2(1f, 0.9f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(spdBtn, "B", "속도 전환 (빠름/보통)", () =>
            {
                _app.AiStepDelay = _app.AiStepDelay > 0.30f ? 0.15f : 0.45f;
                aiLbl.text = $"AI 행동 간격: {_app.AiStepDelay:0.00}초";
            }, 15);

            var replay = DuelUiKit.CreateRect("PersonalReplay", win, new Vector2(.08f, .520f), new Vector2(.92f, .598f),
                Vector2.zero, Vector2.zero);
            var replayLabel = DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Label", replay,
                new Vector2(0f, .40f), new Vector2(.59f, 1f), Vector2.zero, Vector2.zero), "Text",
                $"개인 대국 기록: {(_app.PersonalReplayEnabled ? "켜짐" : "꺼짐")}", 17, 12,
                TextAnchor.MiddleLeft, DuelUiKit.TextPrimary);
            DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Hint", replay,
                Vector2.zero, new Vector2(.59f, .42f), Vector2.zero, Vector2.zero), "Text",
                "다음 대국부터 · 이 기기에만 저장", 12, 10, TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            DuelUiKit.CreateButton(DuelUiKit.CreateRect("Toggle", replay,
                new Vector2(.60f, .1f), new Vector2(1f, .9f), Vector2.zero, Vector2.zero), "Button", "기록 켜기 / 끄기", () =>
                {
                    _app.SetPersonalReplayEnabled(!_app.PersonalReplayEnabled);
                    replayLabel.text = $"개인 대국 기록: {(_app.PersonalReplayEnabled ? "켜짐" : "꺼짐")}";
                }, 15);

            var summon = DuelUiKit.CreateRect("SummonPlayback", win,
                new Vector2(.08f, .418f), new Vector2(.92f, .51f), Vector2.zero, Vector2.zero);
            DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Heading", summon,
                new Vector2(0f, .42f), new Vector2(.53f, 1f), Vector2.zero, Vector2.zero),
                "Text", "소환 연출", 17, 12, TextAnchor.MiddleLeft, DuelUiKit.TextPrimary, FontStyle.Bold);
            _summonHint = DuelUiKit.AddFittedText(DuelUiKit.CreateRect("Hint", summon,
                Vector2.zero, new Vector2(.53f, .44f), Vector2.zero, Vector2.zero),
                "Text", "", 13, 10, TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            for (int i = 0; i < _summonButtons.Length; i++)
            {
                var mode = (SummonPlayback)i;
                var slot = DuelUiKit.CreateRect(mode.ToString(), summon,
                    new Vector2(.54f + .156f * i, .12f), new Vector2(.688f + .156f * i, .91f),
                    Vector2.zero, Vector2.zero);
                _summonButtons[i] = DuelUiKit.CreateButton(slot, "Button", SummonModeLabel(mode), () =>
                {
                    _app.SetSummonMode(mode);
                    RefreshSummonControls();
                }, 16);
            }
            RefreshSummonControls();

            var artwork = DuelUiKit.CreateRect("DuelArtwork", win, new Vector2(.08f, .212f), new Vector2(.92f, .407f),
                Vector2.zero, Vector2.zero);
            var status = DuelUiKit.CreateRect("DuelArtworkStatus", artwork, new Vector2(0f, .53f), new Vector2(.59f, 1f),
                Vector2.zero, Vector2.zero);
            _duelArtStatus = DuelUiKit.AddFittedText(status, "Label", "", 17, 12, TextAnchor.MiddleLeft,
                DuelUiKit.TextPrimary, FontStyle.Bold);
            _duelArtStatus.supportRichText = true;
            var hint = DuelUiKit.CreateRect("DuelArtworkHelp", artwork, Vector2.zero, new Vector2(.59f, .53f),
                Vector2.zero, Vector2.zero);
            DuelUiKit.AddFittedText(hint, "Label", Application.platform == RuntimePlatform.IPhonePlayer
                ? "파일 앱 → 나의 iPhone → YGO Portable\nDuelVisuals 안에 cardart.pack 넣기"
                : "저장 폴더에 DuelVisuals를 넣은 뒤\n다시 불러오기를 누르세요.", 14, 11,
                TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            bool supportsZip = DuelVisualsZipPicker.Supported;
            var reload = DuelUiKit.CreateRect("ReloadDuelArtwork", artwork, new Vector2(.60f, .53f),
                new Vector2(supportsZip ? .80f : 1f, .96f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(reload, "Button", "다시 불러오기", ReloadDuelArtwork, supportsZip ? 13 : 15);
            if (supportsZip)
            {
                var import = DuelUiKit.CreateRect("ImportDuelArtwork", artwork, new Vector2(.81f, .53f),
                    new Vector2(1f, .96f), Vector2.zero, Vector2.zero);
                DuelUiKit.CreateButton(import, "Button", "ZIP 가져오기", () => _app.StartCoroutine(ImportDuelArtwork()), 13);
            }
            var toast = DuelUiKit.CreateRect("ArtworkToast", artwork, new Vector2(.60f, 0f), new Vector2(1f, .49f),
                Vector2.zero, Vector2.zero);
            _duelArtToast = DuelUiKit.AddFittedText(toast, "Label", "", 14, 10, TextAnchor.MiddleCenter, DuelUiKit.GoldAccent);
            _duelArtToast.gameObject.SetActive(false);
            RefreshDuelArtStatus();

            var info = DuelUiKit.CreateRect("Rule", win, new Vector2(.08f, .125f), new Vector2(.51f, .20f),
                Vector2.zero, Vector2.zero);
            DuelUiKit.AddFittedText(info, "Text", "신 마스터 룰 2020", 17, 12, TextAnchor.MiddleLeft, DuelUiKit.TextMuted);
            if (GameAppController.OtherModesEnabled)
            {
                var cloud = DuelUiKit.CreateRect("CloudSave", win, new Vector2(.56f, .125f), new Vector2(.92f, .20f),
                    Vector2.zero, Vector2.zero);
                DuelUiKit.CreateButton(cloud, "Button", "클라우드 저장", _app.OpenSaveSync, 16);
            }

            // Close & Quit
            var closeRt = DuelUiKit.CreateRect("Close", win, new Vector2(0.55f, 0.03f), new Vector2(0.92f, 0.12f), Vector2.zero, Vector2.zero);
            _settingsCloseButton = DuelUiKit.CreateButton(closeRt, "BtnClose", "닫기", () => CloseSettings(), 18, gold: true);

            var quitRt = DuelUiKit.CreateRect("Quit", win, new Vector2(0.08f, 0.03f), new Vector2(0.45f, 0.12f), Vector2.zero, Vector2.zero);
            DuelUiKit.CreateButton(quitRt, "BtnQuit", "게임 종료", () => Application.Quit(), 18);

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
                _duelArtStatus.text = "<color=#FFAA00>카드 일러스트: 미연동</color>";
            else
            {
                string source = CardArtLoader.HasExternalDuelArt ? "별도 일러스트 팩" :
                    CardDataPack.Root != null ? "카드 데이터 ZIP" : "내장 팩";
                _duelArtStatus.text = $"<color=#55FF55>카드 일러스트: " +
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
            _duelArtToast.text = message;
            _duelArtToast.gameObject.SetActive(true);
            if (_duelArtToastTimer != null) _app.StopCoroutine(_duelArtToastTimer);
            _duelArtToastTimer = persistent ? null : _app.StartCoroutine(HideDuelArtToast());
        }

        private IEnumerator HideDuelArtToast()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            _duelArtToast.gameObject.SetActive(false);
            _duelArtToastTimer = null;
        }
    }
}
