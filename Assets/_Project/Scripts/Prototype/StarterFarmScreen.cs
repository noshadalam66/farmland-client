using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine.Networking;
using Newtonsoft.Json.Linq;
using FarmLand.Empire.Networking;
using FarmLand.Empire.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class StarterFarmScreen : MonoBehaviour
    {
        [SerializeField] private string apiOrigin = "https://farm-api.example.com";
        [SerializeField] private string firebaseWebApiKey;
        [SerializeField] private string firebaseAuthDomain;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void FarmlandPrepareProviderAuth(string key, string domain);
        [DllImport("__Internal")] private static extern int FarmlandStartProviderAuth(string providerId);
        [DllImport("__Internal")] private static extern string FarmlandReadProviderAuth();
#endif
        [SerializeField] private GameObject cropMarker;
        [SerializeField] private GameObject expansionGeometry;
        [SerializeField] private GameObject expansionCropMarker;

        [SerializeField] private Camera plotCamera;
        [SerializeField] private Collider starterPlotCollider;
        [SerializeField] private Collider expansionPlotCollider;

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        private Button cancelNativeSignIn;
        private bool nativeSignInCancelled;
#endif
        private VisualElement screenRoot;
        private VisualElement farmNavigation;
        private VisualElement[] farmPages;
        private Button[] farmTabs;
        private Button signOutButton;
        private int selectedFarmTab;
        private const string LanguagePreference = "farmland.language";
        private bool spanish;
        private readonly List<Action> localizedLabels = new List<Action>();
        private const string TouchTargetsPreference = "farmland.large_touch_targets";
        private const string FarmingGuidePreference = "farmland.show_farming_guide";
        private const string PreviousTabKeyPreference = "farmland.previous_tab_key";
        private const string NextTabKeyPreference = "farmland.next_tab_key";
        private static readonly KeyCode[] PreviousTabKeys = { KeyCode.LeftArrow, KeyCode.A, KeyCode.Q };
        private static readonly KeyCode[] NextTabKeys = { KeyCode.RightArrow, KeyCode.D, KeyCode.E };
        private KeyCode previousTabKey;
        private KeyCode nextTabKey;
        private Rect previousSafeArea;
        private Vector2 previousScreenSize;
        private Vector2 previousRootSize;

        private const string LargeTextPreference = "farmland.large_text";
        private const string AnalyticsPreference = "farmland.optional_analytics";
        private bool reportedFarmOpened;
        private const double HudRefreshInterval = 0.25;
        private double nextHudRender;
        private double nextFieldConditionRefresh;
        private TextField supportReference;
        private bool selectingPlot;
        private bool selectingBothPlots;
        private int selectedPlotMask;
        private int dragStartPlot = -1;
        private Button selectBothOnFarm;
        private Button selectPlotOnFarm;
        private Button cancelPlotSelection;
        private PlotCropVisual starterCropVisual;
        private PlotCropVisual expansionCropVisual;
        private StarterFarmApi api;
        private string worldOrigin;
        private FirebaseSession session;
        private FarmState farm;
        private FarmCommand pending;
        private double receivedAt;
        private double? nextFarmRefresh;
        private double FarmElapsedSeconds => reloadRequired ? 0 : Time.realtimeSinceStartupAsDouble - receivedAt;
        private bool busy;
        private bool reloadRequired;
        private bool refreshOnResume;
        private VisualElement signIn;
        private VisualElement controls;
        private TextField email;
        private TextField password;
        private Label status;
        private Label snapshotNotice;
        private Label plot;
        private Label inventorySummary;
        private Foldout warehouse;
        private VisualElement warehouseStock;
        private FarmState warehouseState;
        private DropdownField cropSelector;
        private Dictionary<string, int> displayedCropDurations;
        private Label cropDetails;
        private ProgressBar cropProgress;
        private Label cropCare;
        private VisualElement farmReturnPanel;
        private Label farmReturnDetails;
        private Label nextCrop;
        private Button queueCrop;
        private Button clearCropQueue;
        private Button plantBoth;
        private Button harvestBoth;
        private Button waterCrop;
        private Button installIrrigation;
        private Button hireFarmhand;
        private Button treatPests;
        private Button buyTractor;
        private Button fertilizeCrop;
        private Label otherPlot;
        private DropdownField plotSelector;
        private Button purchaseParcel;
        private VisualElement marketPanel;
        private Foldout financePanel;
        private Foldout priceHistoryPanel;
        private DropdownField priceHistoryCrop;
        private Label priceHistoryDetails;
        private FarmCropSaleDay[] displayedPriceHistory;
        private Label financeDetails;
        private Foldout progressionPanel;
        private Label progressionRank;
        private Label progressionDetails;
        private Button claimDailyQuest;
        private Button claimWeeklyQuest;
        private Button claimSeason;
        private Button claimPrestige;
        private FarmProgression displayedProgression;
        private Label wallet;
        private Label farmHint;
        private Toggle showFarmGuide;
        private readonly Dictionary<string, Button> saleButtons = new Dictionary<string, Button>();
        private Button action;
        private Button refresh;

        private void OnEnable()
        {
            BuildScreen();
            if (cropMarker != null)
            {
                starterCropVisual = cropMarker.GetComponent<PlotCropVisual>();
                cropMarker.SetActive(false);
            }
            if (expansionCropMarker != null)
                expansionCropVisual = expansionCropMarker.GetComponent<PlotCropVisual>();
            if (!Uri.TryCreate(apiOrigin, UriKind.Absolute, out Uri origin) ||
                string.IsNullOrWhiteSpace(firebaseWebApiKey))
            {
                ConfigurationError();
                return;
            }

            try
            {
                api = new StarterFarmApi(origin);
                worldOrigin = origin.GetLeftPart(UriPartial.Authority);
                session = new FirebaseSession(firebaseWebApiKey.Trim());
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!string.IsNullOrWhiteSpace(firebaseAuthDomain))
                    FarmlandPrepareProviderAuth(firebaseWebApiKey.Trim(), firebaseAuthDomain.Trim());
#endif
                Render();
            }
            catch (ArgumentException)
            {
                ConfigurationError();
            }
        }

        private void OnDestroy()
        {
            if (savedCue != null) Destroy(savedCue);
        }

        private void ConfigurationError()
        {
            signIn.SetEnabled(false);
            controls.style.display = DisplayStyle.None;
            status.text = "Set the API origin and Firebase Web API key on Starter Farm Screen.";
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            foreach (int pointer in new List<int>(cameraPointers.Keys)) ReleaseCameraPointer(pointer);
            if (cueSource != null) cueSource.Stop();
            SignOut();
        }

        private void Update()
        {
            UpdateScreenSafeArea();
            double now = Time.realtimeSinceStartupAsDouble;
            if (session != null && now >= nextHudRender)
            {
                nextHudRender = now + HudRefreshInterval;
                Render();
            }
            RefreshDisconnectedFarm();
            RefreshExpiredTownOrders();
            RefreshRegionalForecast();
            RefreshFieldCondition();
            RefreshPoultryAutomation();
            RefreshFactoryFreshness();
            RefreshTownOnArrival();
            CheckPilotMap();
            PollWorldGeneration();
            RefreshTerrainNavigation();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) RefreshOnResume();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) RefreshOnResume();
        }

        private void RefreshOnResume()
        {
            if (session?.SignedIn != true || pending != null) return;
            if (busy)
            {
                refreshOnResume = true;
                return;
            }
            StartCoroutine(Run(null, showReturnSummary: true));
        }

        private void UpdateScreenSafeArea()
        {
            if (screenRoot == null) return;
            Rect safe = Screen.safeArea;
            var screen = new Vector2(Screen.width, Screen.height);
            var layout = new Vector2(screenRoot.layout.width, screenRoot.layout.height);
            if (screen.x <= 0 || screen.y <= 0 || !(layout.x > 0 && layout.y > 0) ||
                (safe == previousSafeArea && screen == previousScreenSize && layout == previousRootSize)) return;

            previousSafeArea = safe;
            previousScreenSize = screen;
            previousRootSize = layout;
            screenRoot.style.paddingLeft = safe.xMin * layout.x / screen.x;
            screenRoot.style.paddingRight = (screen.x - safe.xMax) * layout.x / screen.x;
            screenRoot.style.paddingTop = (screen.y - safe.yMax) * layout.y / screen.y;
            screenRoot.style.paddingBottom = safe.yMin * layout.y / screen.y;
        }

        private void BuildScreen()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            screenRoot = root;
            previousRootSize = Vector2.zero;
            root.Clear();
            BindFarmCamera(root);
            localizedLabels.Clear();
            spanish = PlayerPrefs.GetString(LanguagePreference, "en") == "es";
            root.pickingMode = PickingMode.Position;
            root.UnregisterCallback<ClickEvent>(SelectPlotFromScene);
            root.RegisterCallback<ClickEvent>(SelectPlotFromScene);
            root.UnregisterCallback<PointerDownEvent>(BeginPlotDrag);
            root.UnregisterCallback<PointerUpEvent>(FinishPlotDrag);
            root.RegisterCallback<PointerDownEvent>(BeginPlotDrag);
            root.RegisterCallback<PointerUpEvent>(FinishPlotDrag);
            var panel = new VisualElement();
            panel.style.width = Length.Percent(90);
            panel.style.maxWidth = 420;
            panel.style.maxHeight = Length.Percent(82);
            panel.style.marginTop = 24;
            panel.style.alignSelf = Align.Center;
            panel.style.paddingTop = 16;
            panel.style.paddingBottom = 16;
            panel.style.paddingLeft = 16;
            panel.style.paddingRight = 16;
            panel.style.backgroundColor = new Color(0.13f, 0.18f, 0.14f);
            panel.style.color = Color.white;
            root.Add(panel);
            panel.AddToClassList("farmland-panel");
            panel.EnableInClassList("farmland-touch-targets",
                PlayerPrefs.GetInt(TouchTargetsPreference, Application.isMobilePlatform ? 1 : 0) != 0);
            var title = new Label("FarmLand Empire");
            panel.Add(title);
            var language = new DropdownField("Language / Idioma", new List<string> { "English", "Español" }, spanish ? 1 : 0);
            language.RegisterValueChangedCallback(_ =>
            {
                spanish = language.index == 1;
                PlayerPrefs.SetString(LanguagePreference, spanish ? "es" : "en");
                PlayerPrefs.Save();
                foreach (Action updateLabel in localizedLabels) updateLabel();
                displayedPriceHistory = null;
                warehouseState = null;
                displayedProgression = null;
                if (displayedLeaderboard != null) DisplayLeaderboard(displayedLeaderboard);
                if (session != null) Render();
            });
            panel.Add(language);
            var analytics = new Toggle { text = "Share optional usage counts", value = PlayerPrefs.GetInt(AnalyticsPreference, 0) != 0 };
            analytics.RegisterValueChangedCallback(change =>
            {
                PlayerPrefs.SetInt(AnalyticsPreference, change.newValue ? 1 : 0);
                PlayerPrefs.Save();
            });
            BindLabel(value => analytics.text = value, "Share optional usage counts", "Compartir estadísticas de uso opcionales");
            panel.Add(analytics);
            var largeText = new Toggle { text = "Larger text", value = PlayerPrefs.GetInt(LargeTextPreference, 0) != 0 };
            BindLabel(value => largeText.text = value, "Larger text", "Texto más grande");
            panel.Add(largeText);
            ApplyTextSize(panel, title, largeText.value);
            largeText.RegisterValueChangedCallback(change =>
            {
                ApplyTextSize(panel, title, change.newValue);
                PlayerPrefs.SetInt(LargeTextPreference, change.newValue ? 1 : 0);
                PlayerPrefs.Save();
            });

            signIn = new VisualElement();
            panel.Add(signIn);
            email = new TextField("Email");
            password = new TextField("Password") { isPasswordField = true };
            BindLabel(value => email.label = value, "Email", "Correo electrónico");
            BindLabel(value => password.label = value, "Password", "Contraseña");
            signIn.Add(email);
            signIn.Add(password);
            signIn.Add(LocalizedText(new Button(() => BeginAuthentication(false)), "Sign in", "Iniciar sesión"));
            signIn.Add(LocalizedText(new Button(() => BeginAuthentication(true)), "Create account", "Crear cuenta"));
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(firebaseAuthDomain))
            {
                signIn.Add(LocalizedText(new Button(() => BeginProviderAuthentication("google.com")), "Continue with Google", "Continuar con Google"));
                signIn.Add(LocalizedText(new Button(() => BeginProviderAuthentication("apple.com")), "Continue with Apple", "Continuar con Apple"));
            }
#elif (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(firebaseAuthDomain))
            {
                signIn.Add(LocalizedText(new Button(() => StartCoroutine(NativeProviderAuthentication("google.com"))), "Continue with Google", "Continuar con Google"));
                signIn.Add(LocalizedText(new Button(() => StartCoroutine(NativeProviderAuthentication("apple.com"))), "Continue with Apple", "Continuar con Apple"));
                cancelNativeSignIn = new Button(() => nativeSignInCancelled = true) { text = "Cancel browser sign-in" };
                cancelNativeSignIn.style.display = DisplayStyle.None;
                panel.Add(cancelNativeSignIn);
            }
#endif

            wallet = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            panel.Add(wallet);
            controls = new ScrollView(ScrollViewMode.Vertical);
            controls.style.flexShrink = 1;
            controls.style.minHeight = 0;
            panel.Add(controls);
            cancelPlotSelection = new Button(() => SetPlotSelection(false)) { text = "Cancel plot selection" };
            panel.Add(cancelPlotSelection);
            plot = new Label();
            controls.Add(plot);
            plotSelector = new DropdownField("Plot", new List<string> { "Starter", "Expansion" }, 0);
            controls.Add(plotSelector);
            selectPlotOnFarm = new Button(() => SetPlotSelection(true)) { text = "Select on farm" };
            controls.Add(selectPlotOnFarm);
            selectBothOnFarm = new Button(() => SetPlotSelection(true, both: true)) { text = "Select both fields on farm" };
            controls.Add(selectBothOnFarm);
            otherPlot = new Label();
            otherPlot.style.whiteSpace = WhiteSpace.Normal;
            controls.Add(otherPlot);
            purchaseParcel = new Button(BuyParcel);
            controls.Add(purchaseParcel);
            inventorySummary = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            controls.Add(inventorySummary);
            warehouse = new Foldout { text = "Inventory", value = false };
            BindLabel(value => warehouse.text = value, "Inventory", "Inventario");
            warehouseStock = new VisualElement();
            warehouse.Add(warehouseStock);
            controls.Add(warehouse);
            warehouseState = null;
            farmReturnPanel = new VisualElement();
            farmReturnPanel.style.display = DisplayStyle.None;
            farmReturnPanel.Add(LocalizedText(new Label(), "Ready on your farm", "Listo en tu granja"));
            farmReturnDetails = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            farmReturnPanel.Add(farmReturnDetails);
            farmReturnPanel.Add(LocalizedText(new Button(() => ShowFarmReturn(null)), "Continue", "Continuar"));
            controls.Insert(0, farmReturnPanel);
            cropSelector = new DropdownField("Crop", new List<string> { "Wheat", "Corn", "Rice" }, 0);
            controls.Add(cropSelector);
            nextCrop = new Label();
            controls.Add(nextCrop);
            queueCrop = new Button(() => SubmitCropQueue(false)) { text = "Queue selected crop after harvest" };
            clearCropQueue = new Button(() => SubmitCropQueue(true)) { text = "Clear next crop" };
            controls.Add(queueCrop);
            controls.Add(clearCropQueue);
            plantBoth = new Button(() => WorkBothPlots(false)) { text = "Plant both plots" };
            harvestBoth = new Button(() => WorkBothPlots(true)) { text = "Harvest both plots" };
            controls.Add(plantBoth);
            controls.Add(harvestBoth);
            cropDetails = new Label();
            cropDetails.style.whiteSpace = WhiteSpace.Normal;
            controls.Add(cropDetails);
            BuildRegionalPanel();
            cropProgress = new ProgressBar { lowValue = 0, highValue = 100, title = "Growth 0%" };
            cropProgress.style.display = DisplayStyle.None;
            controls.Add(cropProgress);
            cropCare = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            controls.Add(cropCare);
            waterCrop = new Button(() => TendCrop(true)) { text = "Water crop" };
            fertilizeCrop = new Button(() => TendCrop(false)) { text = "Fertilize crop" };
            controls.Add(waterCrop);
            installIrrigation = new Button(InstallSelectedIrrigation);
            controls.Add(installIrrigation);
            hireFarmhand = new Button(HireSelectedFarmhand);
            controls.Add(hireFarmhand);
            treatPests = new Button(TreatSelectedPests) { text = "Treat pests" };
            controls.Add(treatPests);
            buyTractor = new Button(BuyFarmTractor);
            controls.Add(buyTractor);
            controls.Add(fertilizeCrop);
            action = new Button(SubmitAction);
            controls.Add(action);
            marketPanel = new VisualElement();
            controls.Add(marketPanel);

            financePanel = new Foldout { text = "Farm finances", value = false };
            BindLabel(value => financePanel.text = value, "Farm finances", "Finanzas de la granja");
            financeDetails = new Label();
            financeDetails.style.whiteSpace = WhiteSpace.Normal;
            financePanel.Add(financeDetails);
            marketPanel.Add(financePanel);
            priceHistoryPanel = new Foldout { text = "Seven-day crop sale history", value = false };
            BindLabel(value => priceHistoryPanel.text = value, "Seven-day crop sale history", "Historial de ventas de los últimos siete días");
            priceHistoryCrop = new DropdownField("Crop", new List<string>(Array.ConvertAll(FarmInventory.CropCodes, CropLabel)), 0);
            priceHistoryDetails = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            priceHistoryCrop.RegisterValueChangedCallback(_ => RenderPriceHistory(farm?.Market?.History));
            priceHistoryPanel.Add(priceHistoryCrop);
            priceHistoryPanel.Add(priceHistoryDetails);
            marketPanel.Add(priceHistoryPanel);
            displayedPriceHistory = null;
            saleButtons.Clear();
            foreach (string crop in FarmInventory.CropCodes)
            {
                var sell = new Button(() => SellCrop(crop));
                saleButtons.Add(crop, sell);
                marketPanel.Add(sell);
            }
            refresh = LocalizedText(new Button(() => StartCoroutine(Run(null))), "Refresh farm", "Actualizar granja");
            controls.Add(refresh);
            BuildWorldControls();
            signOutButton = LocalizedText(new Button(SignOut), "Sign out", "Cerrar sesión");
            controls.Add(signOutButton);

            farmHint = new Label();
            farmHint.style.whiteSpace = WhiteSpace.Normal;
            controls.Add(farmHint);
            showFarmGuide = new Toggle { text = "Show farming guide", value = PlayerPrefs.GetInt(FarmingGuidePreference, 1) != 0 };
            showFarmGuide.RegisterValueChangedCallback(change =>
            {
                PlayerPrefs.SetInt(FarmingGuidePreference, change.newValue ? 1 : 0);
                PlayerPrefs.Save();
                Render();
            });
            BindLabel(value => showFarmGuide.text = value, "Show farming guide", "Mostrar guía de la granja");
            controls.Add(showFarmGuide);
            BuildLivestockPanel();
            progressionPanel = new Foldout { text = "Farm progression", value = false };
            BindLabel(value => progressionPanel.text = value, "Farm progression", "Progreso de la granja");
            progressionRank = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            progressionDetails = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            progressionPanel.Add(progressionRank);
            progressionPanel.Add(progressionDetails);
            claimDailyQuest = new Button(() => ClaimRecurringQuest(false));
            claimWeeklyQuest = new Button(() => ClaimRecurringQuest(true));
            claimSeason = new Button(() => ClaimProgressionReward(false));
            claimPrestige = new Button(() => ClaimProgressionReward(true));
            progressionPanel.Add(claimDailyQuest);
            progressionPanel.Add(claimWeeklyQuest);
            progressionPanel.Add(claimSeason);
            progressionPanel.Add(claimPrestige);
            controls.Add(progressionPanel);
            displayedProgression = null;
            BuildMillPanel();
            BuildBakeryPanel();
            BuildIndustryPanel();
            BuildTownPanel();
            BuildProfilePanel();
            BuildLeaderboardPanel();
            BuildFarmNavigation(panel, refresh);
            status = new Label();
            status.AddToClassList("farmland-operation-status");
            status.style.whiteSpace = WhiteSpace.Normal;
            status.style.flexShrink = 0;
            panel.Add(status);
            snapshotNotice = new Label();
            snapshotNotice.style.whiteSpace = WhiteSpace.Normal;
            snapshotNotice.style.flexShrink = 0;
            panel.Add(snapshotNotice);
            supportReference = new TextField("Support reference") { isReadOnly = true };
            supportReference.style.flexShrink = 0;
            panel.Add(supportReference);
            SetSupportReference(null);
        }

        private void BuildFarmNavigation(VisualElement panel, VisualElement refreshButton)
        {
            string[] tabs = { "Farm", "Animals", "Build", "Market", "More" };
            string[] spanishTabs = { "Granja", "Animales", "Construir", "Mercado", "Más" };
            previousTabKey = PreviousTabKeys[Mathf.Clamp(PlayerPrefs.GetInt(PreviousTabKeyPreference), 0, PreviousTabKeys.Length - 1)];
            nextTabKey = NextTabKeys[Mathf.Clamp(PlayerPrefs.GetInt(NextTabKeyPreference), 0, NextTabKeys.Length - 1)];
            farmPages = new VisualElement[tabs.Length];
            farmTabs = new Button[tabs.Length];
            farmNavigation = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            farmNavigation.style.display = DisplayStyle.None;
            panel.Add(farmNavigation);

            // Keep the existing panels and callbacks. Move complete sections between pages.
            VisualElement[] existing = new List<VisualElement>(controls.contentContainer.Children()).ToArray();
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                farmPages[i] = new VisualElement();
                var button = LocalizedText(new Button(() => SelectFarmTab(index)), tabs[i], spanishTabs[i]);
                button.style.flexGrow = 1;
                button.style.minHeight = 44;
                BindLabel(value => button.tooltip = value, $"Open {tabs[i]}", $"Abrir {spanishTabs[i]}");
                button.RegisterCallback<KeyDownEvent>(evt =>
                {
                    int destination = evt.keyCode switch
                    {
                        var key when key == previousTabKey => (index + farmTabs.Length - 1) % farmTabs.Length,
                        var key when key == nextTabKey => (index + 1) % farmTabs.Length,
                        KeyCode.Home => 0,
                        KeyCode.End => farmTabs.Length - 1,
                        _ => -1
                    };
                    if (destination < 0 || busy) return;
                    SelectFarmTab(destination);
                    farmTabs[destination].Focus();
                    evt.StopPropagation();
                });
                farmTabs[i] = button;
                farmNavigation.Add(button);
                controls.Add(farmPages[i]);
            }

            foreach (VisualElement element in existing)
            {
                if (element == farmReturnPanel) continue;
                int page = element == livestockPanel ? 1
                    : element == industryPanel || element == townPanel ? 2
                    : element == marketPanel || element == warehouse || element == warehousePanel ||
                      element == millPanel || element == bakeryPanel ? 3
                    : element == progressionPanel || element == leaderboardPanel ||
                      element == profilePanel || element == privacyPanel || element == signOutButton ? 4 : 0;
                element.RemoveFromHierarchy();
                farmPages[page].Add(element);
            }

            refreshButton.style.minHeight = 44;
            BuildHelpAndSettings(farmPages[4], panel);
            SelectFarmTab(0);
        }

        private void SelectFarmTab(int index)
        {
            selectedFarmTab = index;
            for (int i = 0; i < farmPages.Length; i++)
            {
                bool active = i == selectedFarmTab;
                farmPages[i].style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
                farmTabs[i].style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
                farmTabs[i].style.borderBottomWidth = active ? 3 : 1;
                farmTabs[i].style.borderBottomColor = active ? new Color(0.79f, 0.88f, 0.59f) : new Color(0.36f, 0.43f, 0.38f);
            }
            controls.scrollOffset = Vector2.zero;
        }

        private void BuildHelpAndSettings(VisualElement page, VisualElement panel)
        {
            const string FrameRatePreference = "farmland.frame_rate";
            const string GraphicsPreference = "farmland.graphics_quality";
            var settings = new Foldout { value = false };
            BindLabel(value => settings.text = value, "Settings", "Ajustes");
            var touchTargets = new Toggle
            {
                text = "Larger controls",
                value = panel.ClassListContains("farmland-touch-targets")
            };
            touchTargets.RegisterValueChangedCallback(change =>
            {
                panel.EnableInClassList("farmland-touch-targets", change.newValue);
                PlayerPrefs.SetInt(TouchTargetsPreference, change.newValue ? 1 : 0);
                PlayerPrefs.Save();
            });
            BindLabel(value => touchTargets.text = value, "Larger controls", "Controles más grandes");
            settings.Add(touchTargets);
            var frameRate = new DropdownField("Frame rate", new List<string> { "Device default", "30 FPS", "60 FPS" },
                Mathf.Clamp(PlayerPrefs.GetInt(FrameRatePreference, 0), 0, 2));
            void SetFrameRate()
            {
                if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer)
                    Application.targetFrameRate = frameRate.index == 1 ? 30 : frameRate.index == 2 ? 60 : -1;
            }
            SetFrameRate();
            frameRate.RegisterValueChangedCallback(_ =>
            {
                PlayerPrefs.SetInt(FrameRatePreference, frameRate.index);
                PlayerPrefs.Save();
                SetFrameRate();
            });
            frameRate.style.display = Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer
                ? DisplayStyle.Flex : DisplayStyle.None;
            BindLabel(value => frameRate.label = value, "Frame rate", "Fotogramas por segundo");
            settings.Add(frameRate);
            int defaultQuality = Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer ? 0 : 1;
            int quality = Mathf.Clamp(PlayerPrefs.GetInt(GraphicsPreference, defaultQuality), 0, 2);
            var graphics = new DropdownField("Graphics quality", new List<string> { "Low", "Medium", "High" }, quality);
            BindLabel(label =>
            {
                graphics.label = label;
                graphics.choices = spanish
                    ? new List<string> { "Baja", "Media", "Alta" }
                    : new List<string> { "Low", "Medium", "High" };
                graphics.SetValueWithoutNotify(graphics.choices[quality]);
            }, "Graphics quality", "Calidad gráfica");
            ApplyGraphicsQuality(quality);
            graphics.RegisterValueChangedCallback(_ =>
            {
                if (graphics.index < 0) return;
                quality = graphics.index;
                ApplyGraphicsQuality(quality);
                PlayerPrefs.SetInt(GraphicsPreference, quality);
                PlayerPrefs.Save();
            });
            settings.Add(graphics);
            AddAccessibilitySettings(settings, panel);
            settings.Add(BuildTabKeySetting(PreviousTabKeyPreference, PreviousTabKeys,
                "Previous tab key", "Tecla de pestaña anterior", key => previousTabKey = key));
            settings.Add(BuildTabKeySetting(NextTabKeyPreference, NextTabKeys,
                "Next tab key", "Tecla de pestaña siguiente", key => nextTabKey = key));
            page.Add(settings);

            var help = new Foldout { value = false };
            BindLabel(value => help.text = value, "Help", "Ayuda");
            (string English, string Spanish)[] instructions =
            {
                ("Farm · Buy the starter parcel, plant seeds, and harvest when the timer ends.",
                    "Granja · Compra la parcela inicial, siembra y cosecha cuando termine el tiempo."),
                ("World · Pick a region and preview its terrain before generating it.",
                    "Mundo · Elige una región y previsualiza el terreno antes de generarlo."),
                ("Reconnect · Refresh the farm after a connection loss. Use the support reference when reporting an error.",
                    "Conexión · Actualiza la granja si pierdes la conexión. Incluye la referencia de soporte al informar de un error."),
                ("Account · Review your profile, privacy, and deletion options under More.",
                    "Cuenta · Consulta tu perfil, privacidad y opciones de eliminación en Más.")
            };
            foreach (var item in instructions)
                help.Add(LocalizedText(new Label { style = { whiteSpace = WhiteSpace.Normal } }, item.English, item.Spanish));
            page.Add(help);
        }

        private DropdownField BuildTabKeySetting(string preference, KeyCode[] keys,
            string english, string spanishText, Action<KeyCode> apply)
        {
            int selected = Mathf.Clamp(PlayerPrefs.GetInt(preference), 0, keys.Length - 1);
            var setting = new DropdownField { label = english };
            BindLabel(label =>
            {
                setting.label = label;
                var choices = new List<string>(keys.Length);
                foreach (KeyCode key in keys)
                {
                    choices.Add(key switch
                    {
                        KeyCode.LeftArrow => Translate("Left arrow", "Flecha izquierda"),
                        KeyCode.RightArrow => Translate("Right arrow", "Flecha derecha"),
                        _ => key.ToString(),
                    });
                }
                setting.choices = choices;
                setting.SetValueWithoutNotify(choices[selected]);
            }, english, spanishText);
            setting.RegisterValueChangedCallback(_ =>
            {
                if (setting.index < 0) return;
                selected = setting.index;
                apply(keys[selected]);
                PlayerPrefs.SetInt(preference, selected);
                PlayerPrefs.Save();
            });
            return setting;
        }

        private static void ApplyGraphicsQuality(int quality)
        {
            QualitySettings.antiAliasing = quality == 2 ? 4 : quality == 1 ? 2 : 0;
            QualitySettings.shadows = quality == 0 ? ShadowQuality.Disable
                : quality == 1 ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.shadowResolution = quality == 2 ? ShadowResolution.High : ShadowResolution.Low;
            QualitySettings.shadowDistance = quality == 2 ? 60f : 25f;
        }

        private string Translate(string english, string spanishText) => spanish ? spanishText : english;

        private void BindLabel(Action<string> apply, string english, string spanishText)
        {
            void UpdateLabel() => apply(Translate(english, spanishText));
            localizedLabels.Add(UpdateLabel);
            UpdateLabel();
        }

        private T LocalizedText<T>(T element, string english, string spanishText) where T : TextElement
        {
            BindLabel(value => element.text = value, english, spanishText);
            return element;
        }

        private static void ApplyTextSize(VisualElement panel, Label title, bool large)
        {
            panel.style.fontSize = large ? 18 : 14;
            title.style.fontSize = large ? 28 : 24;
        }

        private void SetSupportReference(string reference)
        {
            if (supportReference == null) return;
            supportReference.SetValueWithoutNotify(reference ?? string.Empty);
            supportReference.style.display = string.IsNullOrEmpty(reference) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void BeginAuthentication(bool createAccount)
        {
            if (busy || session == null || session.SignedIn) return;
            if (string.IsNullOrWhiteSpace(email.value) || string.IsNullOrEmpty(password.value))
            {
                status.text = "Enter your email and password.";
                return;
            }

            string secret = password.value;
            password.value = string.Empty;
            StartCoroutine(Authenticate(email.value.Trim(), secret, createAccount));
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private void BeginProviderAuthentication(string provider)
        {
            if (busy || session == null || session.SignedIn) return;
            if (FarmlandStartProviderAuth(provider) == 0)
            {
                status.text = "Provider sign-in is unavailable. Check the connection and try again.";
                return;
            }
            StartCoroutine(CompleteProviderAuthentication());
        }

        private IEnumerator CompleteProviderAuthentication()
        {
            busy = true;
            status.text = "Complete sign-in in the browser window.";
            Render();
            string response;
            do
            {
                yield return null;
                response = FarmlandReadProviderAuth();
            } while (string.IsNullOrEmpty(response));

            JObject result = null;
            try { result = JObject.Parse(response); }
            catch (Newtonsoft.Json.JsonException) { }
            busy = false;
            if (result == null || !session.AcceptProviderSession(result))
            {
                status.text = (string)result?["error"] == "auth/account-exists-with-different-credential"
                    ? "This email already uses another sign-in method. Use that method to open your existing farm."
                    : "Provider sign-in could not be completed.";
                Render();
                yield break;
            }
            yield return Run(null, showReturnSummary: true);
        }
#endif

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        private IEnumerator NativeProviderAuthentication(string provider)
        {
            if (busy || session == null || session.SignedIn || !worldOrigin.StartsWith("https://", StringComparison.Ordinal)) yield break;
            busy = true;
            nativeSignInCancelled = false;
            cancelNativeSignIn.style.display = DisplayStyle.Flex;
            status.text = "Starting browser sign-in…";
            Render();
            try
            {
                var secret = new byte[32];
                using (var random = RandomNumberGenerator.Create()) random.GetBytes(secret);
                string verifier = BitConverter.ToString(secret).Replace("-", "").ToLowerInvariant();
                string challenge;
                using (var sha = SHA256.Create())
                    challenge = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(verifier))).Replace("-", "").ToLowerInvariant();

                JObject started = null;
                yield return NativeAuthRequest("start", new JObject { ["challenge"] = challenge, ["provider"] = provider },
                    (code, data) => { if (code == 200) started = data; });
                string id = (string)started?["session"];
                string pairingCode = (string)started?["pairingCode"];
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(pairingCode))
                {
                    status.text = "Browser sign-in is unavailable.";
                    yield break;
                }

                status.text = $"Enter this code in your browser: {pairingCode.ToUpperInvariant()}. Return here after signing in.";
                yield return new WaitForSecondsRealtime(2);
                if (nativeSignInCancelled) yield break;
                Application.OpenURL(worldOrigin + "/v1/native-auth/browser#session=" + Uri.EscapeDataString(id) +
                    "&provider=" + Uri.EscapeDataString(provider));
                double expires = Time.realtimeSinceStartupAsDouble + 295;
                while (!nativeSignInCancelled && Time.realtimeSinceStartupAsDouble < expires)
                {
                    yield return new WaitForSecondsRealtime(2);
                    long code = 0;
                    string token = null;
                    yield return NativeAuthRequest("redeem", new JObject { ["session"] = id, ["verifier"] = verifier },
                        (response, data) => { code = response; token = (string)data?["token"]; });
                    if (nativeSignInCancelled) yield break;
                    if (!string.IsNullOrEmpty(token))
                    {
                        string firebaseToken = null;
                        yield return session.AuthenticateWithCustomToken(token, value => firebaseToken = value);
                        if (firebaseToken != null) break;
                        status.text = "Could not finish sign-in. Start again.";
                        yield break;
                    }
                    if (code == 202 || code == 0 || code >= 500) continue;
                    break;
                }
                if (!session.SignedIn)
                {
                    status.text = "Browser sign-in expired. Start again.";
                    yield break;
                }
            }
            finally
            {
                if (nativeSignInCancelled) status.text = "Browser sign-in cancelled.";
                cancelNativeSignIn.style.display = DisplayStyle.None;
                busy = false;
                Render();
            }
            yield return Run(null, showReturnSummary: true);
        }

        private IEnumerator NativeAuthRequest(string action, JObject body, Action<long, JObject> complete)
        {
            using var request = new UnityWebRequest(worldOrigin + "/v1/native-auth/" + action, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString())),
                downloadHandler = new DownloadHandlerBuffer(),
                redirectLimit = 0,
                timeout = 10,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();
            JObject response = null;
            if (request.responseCode == 200)
            {
                try { response = JObject.Parse(request.downloadHandler.text); }
                catch (Newtonsoft.Json.JsonException) { }
            }
            complete(request.responseCode, response);
        }
#endif

        private IEnumerator Authenticate(string address, string secret, bool createAccount)
        {
            busy = true;
            status.text = createAccount ? "Creating your account…" : "Signing in…";
            Render();
            string token = null;
            yield return session.Authenticate(address, secret, createAccount, value => token = value);
            busy = false;

            if (token == null)
            {
                status.text = createAccount
                    ? "Could not create the account. Check your email, password, and connection. If you already have an account, sign in."
                    : "Could not sign in. Check your account and connection.";
                Render();
                yield break;
            }
            yield return Run(null, showReturnSummary: true);
        }

        private void SignOut()
        {
            session?.SignOut();
            reportedFarmOpened = false;
            ShowFarmReturn(null);
            SetSupportReference(null);
            ClearTerrainView();
            if (worldPanel != null) worldPanel.style.display = DisplayStyle.None;
            selectingPlot = false;
            nextResidentRefresh = 0;
            selectionKey = null;
            failedWorldRequestId = null;
            SetCancellableWorld(null);
            SetDeletableWorld(null);
            ResetWorldParcels();
            farm = null;
            if (plotSelector != null) plotSelector.index = 0;
            pending = null;
            reloadRequired = false;
            nextFarmRefresh = null;
            refreshOnResume = false;
            busy = false;
            ClearLeaderboard();
            DisplayProfile(null);
            if (password != null) password.value = string.Empty;
            if (status != null) status.text = string.Empty;
            if (farmPages != null) SelectFarmTab(0);
            if (session != null) Render();
        }

        private bool NeedsStarterParcel => farm?.StarterParcel?.Owned == false;

        private bool ExpansionSelected => farm?.Expansion?.Owned == true && plotSelector.index == 1;

        private FarmPlot SelectedPlot => ExpansionSelected ? farm.Expansion.Plot : farm?.Plot;

        private double RemainingSeconds(FarmPlot crop)
        {
            if (crop == null) return 0;
            double elapsed = FarmElapsedSeconds;
            return Math.Max(0, (crop.ReadyAt - farm.ServerTime).TotalSeconds - elapsed);
        }

        private void Render()
        {
            bool signedIn = session.SignedIn;
            RenderCropVisual(cropMarker, starterCropVisual, signedIn ? farm?.Plot : null);
            signIn.style.display = signedIn ? DisplayStyle.None : DisplayStyle.Flex;
            wallet.style.display = signedIn && farm?.Wallet != null && !selectingPlot
                ? DisplayStyle.Flex : DisplayStyle.None;
            controls.style.display = signedIn && !selectingPlot ? DisplayStyle.Flex : DisplayStyle.None;
            farmNavigation.style.display = controls.style.display;
            farmNavigation.SetEnabled(!busy);
            cancelPlotSelection.style.display = signedIn && selectingPlot ? DisplayStyle.Flex : DisplayStyle.None;
            signIn.SetEnabled(!busy);
            controls.SetEnabled(!busy);
            bool showSnapshot = signedIn && reloadRequired && farm != null;
            snapshotNotice.style.display = showSnapshot ? DisplayStyle.Flex : DisplayStyle.None;
            if (showSnapshot)
                snapshotNotice.text = $"Read-only farm · Last synced {farm.ServerTime.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC";
            FarmPlot selected = SelectedPlot;
            double remaining = RemainingSeconds(selected);
            bool canChooseCrop = farm?.Inventory.HasCropVariety == true;
            bool emptyPlot = farm != null && !NeedsStarterParcel && selected == null;
            bool expansionOwned = farm?.Expansion?.Owned == true;
            if (expansionGeometry != null) expansionGeometry.SetActive(signedIn && expansionOwned);
            RenderCropVisual(expansionCropMarker, expansionCropVisual, signedIn && expansionOwned ? farm.Expansion.Plot : null);

            farmHint.text = showFarmGuide.value ? FarmHint(RemainingSeconds(farm?.Plot)) : string.Empty;
            farmHint.style.display = string.IsNullOrEmpty(farmHint.text) ? DisplayStyle.None : DisplayStyle.Flex;
            plotSelector.style.display = expansionOwned ? DisplayStyle.Flex : DisplayStyle.None;
            plotSelector.SetEnabled(!busy && pending == null);
            bool canSelectFields = expansionOwned && plotCamera != null && starterPlotCollider != null &&
                expansionPlotCollider != null && fixedFarm != null && fixedFarm.activeInHierarchy;
            selectPlotOnFarm.style.display = canSelectFields ? DisplayStyle.Flex : DisplayStyle.None;
            selectPlotOnFarm.SetEnabled(!busy && !reloadRequired && pending == null);
            selectBothOnFarm.style.display = canSelectFields && farm?.BulkFieldsEnabled == true
                ? DisplayStyle.Flex : DisplayStyle.None;
            selectBothOnFarm.SetEnabled(!busy && !reloadRequired && pending == null);
            otherPlot.style.display = expansionOwned ? DisplayStyle.Flex : DisplayStyle.None;
            if (expansionOwned)
            {
                FarmPlot inactivePlot = ExpansionSelected ? farm.Plot : farm.Expansion.Plot;
                string inactiveName = ExpansionSelected ? "Starter" : "Expansion";
                otherPlot.text = $"{inactiveName} plot · {PlotStatus(inactivePlot, RemainingSeconds(inactivePlot))}";
            }

            bool canBuy = !NeedsStarterParcel && farm?.Expansion != null && !expansionOwned && farm.Wallet != null;
            purchaseParcel.style.display = canBuy ? DisplayStyle.Flex : DisplayStyle.None;
            if (canBuy)
            {
                purchaseParcel.text = $"Buy expansion · {farm.Expansion.Price} coins";
                purchaseParcel.SetEnabled(!busy && !reloadRequired && pending == null &&
                    farm.Wallet.Coins >= farm.Expansion.Price);
            }
            RefreshCropChoices();
            bool showQueue = farm?.FieldQueueEnabled == true && selected != null;
            cropSelector.style.display = canChooseCrop && (emptyPlot || showQueue) ? DisplayStyle.Flex : DisplayStyle.None;
            nextCrop.style.display = showQueue ? DisplayStyle.Flex : DisplayStyle.None;
            queueCrop.style.display = showQueue ? DisplayStyle.Flex : DisplayStyle.None;
            bool hasQueuedCrop = !string.IsNullOrEmpty(selected?.QueuedCrop);
            clearCropQueue.style.display = showQueue && hasQueuedCrop ? DisplayStyle.Flex : DisplayStyle.None;
            string selectedCrop = canChooseCrop ? cropSelector.value.ToLowerInvariant() : "wheat";
            int seedPrice = SeedPrice(selectedCrop);
            int reserved = selected?.ReservedSeedCoins ?? 0;
            int coins = farm?.Wallet?.Coins ?? 0;
            bool canQueue = showQueue && !busy && !reloadRequired && pending == null;
            queueCrop.text = seedPrice > 0 ? $"Queue crop · {seedPrice} coins" : "Queue crop";
            queueCrop.SetEnabled(canQueue && (long)coins + reserved >= seedPrice &&
                !string.Equals(selected?.QueuedCrop, selectedCrop, StringComparison.OrdinalIgnoreCase));
            clearCropQueue.text = reserved > 0 ? $"Clear queue · refund {reserved} coins" : "Clear queue";
            clearCropQueue.SetEnabled(canQueue);
            if (showQueue)
                nextCrop.text = hasQueuedCrop ? $"Next crop: {CropLabel(selected.QueuedCrop)}" : "Next crop: none";
            cropSelector.SetEnabled(!busy && !reloadRequired && pending == null);
            bool showBulk = farm?.BulkFieldsEnabled == true && expansionOwned && !NeedsStarterParcel;
            plantBoth.style.display = showBulk && farm.Plot == null && farm.Expansion.Plot == null
                ? DisplayStyle.Flex : DisplayStyle.None;
            harvestBoth.style.display = showBulk && farm.Plot != null && farm.Expansion.Plot != null
                ? DisplayStyle.Flex : DisplayStyle.None;
            plantBoth.text = seedPrice > 0 ? $"Plant both · {seedPrice * 2} coins" : "Plant both";
            plantBoth.SetEnabled(CanWorkBothPlots(false));
            harvestBoth.SetEnabled(CanWorkBothPlots(true));
            RenderCropDetails(emptyPlot, selectedCrop);
            RenderRegionalPanel();
            cropProgress.style.display = selected == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (selected != null)
            {
                int percent = Mathf.FloorToInt(100 * CropGrowth(selected, remaining));
                if (cropProgress.value != percent)
                {
                    cropProgress.value = percent;
                    cropProgress.title = $"Growth {percent}%";
                }
            }
            FarmIrrigation irrigation = farm?.Irrigation;
            bool irrigated = (ExpansionSelected ? irrigation?.Expansion : irrigation?.Starter) == true;
            installIrrigation.style.display = irrigation != null && !NeedsStarterParcel ? DisplayStyle.Flex : DisplayStyle.None;
            if (irrigation != null)
                installIrrigation.text = irrigated ? "Irrigation installed" : $"Install irrigation · {irrigation.Price} coins";
            installIrrigation.SetEnabled(CanInstallIrrigation());
            FarmhandOffer offer = farm?.Farmhand;
            hireFarmhand.style.display = offer?.Unlocked == true && selected != null && remaining > 0
                ? DisplayStyle.Flex : DisplayStyle.None;
            if (offer != null)
                hireFarmhand.text = selected?.FarmhandUsed == true ? "Farmhand already hired"
                    : $"Hire farmhand · {offer.Price} coins · save up to {offer.MaxSeconds}s";
            hireFarmhand.SetEnabled(CanHireFarmhand());
            FarmTractor tractor = farm?.Tractor;
            buyTractor.style.display = tractor?.Unlocked == true ? DisplayStyle.Flex : DisplayStyle.None;
            if (tractor != null)
                buyTractor.text = tractor.Owned ? "Tractor owned"
                    : $"Buy tractor · {tractor.Price} coins · new crops grow {tractor.ReductionPercent}% faster";
            buyTractor.SetEnabled(CanBuyTractor());
            RenderCropCare(selected, remaining);
            RenderWarehouse();

            plot.text = farm == null ? (busy ? "Loading farm…" : "Farm unavailable")
                : NeedsStarterParcel ? "Starter parcel available" : PlotStatus(selected, remaining);
            action.text = pending != null ? "Retry action"
                : NeedsStarterParcel ? $"Buy starter parcel · {farm.StarterParcel.Price} voucher credits"
                : selected == null ? (seedPrice > 0 ? $"Plant · {seedPrice} coins" : "Plant") : "Harvest";
            action.SetEnabled(!busy && (pending != null ||
                (!reloadRequired && farm != null && remaining <= 0 && (!emptyPlot || coins >= seedPrice))));
            refresh.SetEnabled(!busy && pending == null);
            requestTerrain?.SetEnabled(!busy && !reloadRequired && pending == null);
            RenderLivestock();
            RenderProgression();
            RenderMill();
            RenderBakery();
            RenderIndustry();
            RenderTown();

            bool marketAvailable = farm?.Wallet != null && farm.Market != null;
            marketPanel.style.display = marketAvailable ? DisplayStyle.Flex : DisplayStyle.None;
            if (!marketAvailable) return;
            FarmCropSaleDay[] history = farm.Market.History;
            priceHistoryPanel.style.display = history != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (!ReferenceEquals(history, displayedPriceHistory)) RenderPriceHistory(history);
            FarmFinance finance = farm.Finance;
            financePanel.style.display = finance != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (finance != null)
            {
                string details = $"Seven-day period · {finance.PeriodStart} to {finance.PeriodEnd} UTC\n" +
                    $"Revenue {finance.Revenue:N0} · Expenses {finance.Expenses:N0} · Refunds {finance.Refunds:N0}\n" +
                    $"Net cash flow {finance.CashFlow:N0} coins\nEstimated stock value {finance.InventoryValue:N0} coins\n" +
                    $"Open contracts {finance.OpenContracts} · {finance.OpenContractValue:N0} coins";
                if (spanish)
                    details = $"Período de siete días · {finance.PeriodStart} a {finance.PeriodEnd} UTC\n" +
                        $"Ingresos {finance.Revenue:N0} · Gastos {finance.Expenses:N0} · Reembolsos {finance.Refunds:N0}\n" +
                        $"Flujo de caja neto {finance.CashFlow:N0} monedas\nValor estimado de existencias {finance.InventoryValue:N0} monedas\n" +
                        $"Contratos abiertos {finance.OpenContracts} · {finance.OpenContractValue:N0} monedas";
                if (financeDetails.text != details) financeDetails.text = details;
            }
            wallet.text = Translate($"Coins {farm.Wallet.Coins:N0}", $"Monedas {farm.Wallet.Coins:N0}");
            foreach (var entry in saleButtons)
            {
                int price = (farm.Market.NextSalePrices ?? farm.Market.SellPrices).Count(entry.Key);
                entry.Value.style.display = price > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                entry.Value.text = Translate($"Sell {CropLabel(entry.Key)} · {price} coins", $"Vender {ProductName(entry.Key)} · {price} monedas");
                entry.Value.SetEnabled(!busy && !reloadRequired && pending == null &&
                    price > 0 && farm.Inventory.Count(entry.Key) > 0);
            }
        }

        private void RenderPriceHistory(FarmCropSaleDay[] history)
        {
            displayedPriceHistory = history;
            int index = priceHistoryCrop.index;
            if (history == null || index < 0 || index >= FarmInventory.CropCodes.Length) return;
            string crop = FarmInventory.CropCodes[index];
            var lines = new List<string>();
            foreach (FarmCropSaleDay sale in history)
                if (sale.Crop == crop && sale.Units > 0)
                    lines.Add(Translate($"{sale.Day} UTC · {(double)sale.Revenue / sale.Units:0.##} coins/unit · {sale.Units} sold",
                        $"{sale.Day} UTC · {(double)sale.Revenue / sale.Units:0.##} monedas/unidad · {sale.Units} vendidas"));
            priceHistoryDetails.text = lines.Count > 0 ? string.Join("\n", lines) : Translate("No sales in the last seven UTC days.", "No hubo ventas en los últimos siete días UTC.");
        }

        private void RenderProgression()
        {
            FarmProgression progression = farm?.Progression;
            progressionPanel.style.display = progression != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (progression == null) return;
            bool canAct = !busy && !reloadRequired && pending == null;
            RenderQuestClaim(claimDailyQuest, "daily", progression.Daily, canAct);
            RenderQuestClaim(claimWeeklyQuest, "weekly", progression.Weekly, canAct);
            claimSeason.SetEnabled(canAct && progression.Season?.CanClaim == true);
            claimPrestige.SetEnabled(canAct && progression.CanPrestige);
            if (ReferenceEquals(progression, displayedProgression)) return;
            displayedProgression = progression;
            string xp = progression.NextLevelAt.HasValue
                ? $"{progression.XP:N0}/{progression.NextLevelAt.Value:N0} XP"
                : $"{progression.XP:N0} XP";
            progressionRank.text = Translate($"Level {progression.Level} · {progression.Title} · {xp}", $"Nivel {progression.Level} · {ProgressionTitle(progression)} · {xp}");
            if (progression.Prestige > 0) progressionRank.text += Translate($" · Prestige {progression.Prestige}", $" · Prestigio {progression.Prestige}");
            claimSeason.style.display = progression.Season != null ? DisplayStyle.Flex : DisplayStyle.None;
            claimPrestige.style.display = progression.PrestigeAt > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            claimPrestige.text = progression.CanPrestige ? Translate("Claim prestige", "Obtener prestigio") : Translate($"Next prestige at {progression.PrestigeAt:N0} XP", $"Siguiente prestigio con {progression.PrestigeAt:N0} XP");
            var details = new List<string>();
            foreach (FarmUnlock unlock in progression.Unlocks ?? Array.Empty<FarmUnlock>())
                if (!unlock.Unlocked) details.Add(Translate($"Level {unlock.Level} · {unlock.Name}", $"Nivel {unlock.Level} · {ProgressionUnlockName(unlock)}"));
            AddProgressionGoals(details, progression.Achievements);
            if (progression.Daily != null)
            {
                details.Add(Translate($"Daily quests reset {progression.Daily.End} UTC", $"Las misiones diarias se reinician el {progression.Daily.End} UTC"));
                AddProgressionGoals(details, progression.Daily.Goals);
            }
            if (progression.Weekly != null)
            {
                details.Add(Translate($"Weekly quests reset {progression.Weekly.End} UTC", $"Las misiones semanales se reinician el {progression.Weekly.End} UTC"));
                AddProgressionGoals(details, progression.Weekly.Goals);
            }
            FarmSeason season = progression.Season;
            if (season != null)
            {
                details.Add(Translate($"Season ends {season.End} UTC", $"La temporada termina el {season.End} UTC"));
                AddProgressionGoals(details, season.Goals);
                claimSeason.text = season.Claimed ? Translate("Season reward claimed", "Recompensa de temporada recogida") : Translate($"Claim season reward · {season.Reward} coins", $"Recoger recompensa de temporada · {season.Reward} monedas");
            }
            progressionDetails.text = string.Join("\n", details);
        }

        private void AddProgressionGoals(List<string> details, FarmAchievement[] goals)
        {
            foreach (FarmAchievement goal in goals ?? Array.Empty<FarmAchievement>())
                details.Add($"{ProgressionGoalName(goal)} · {(goal.Completed ? Translate("Complete", "Completada") : $"{goal.Progress}/{goal.Target}")}");
        }

        private string ProgressionTitle(FarmProgression progression) => spanish ? progression.Level switch
        {
            1 => "Principiante", 2 => "Ganadero", 3 => "Emprendedor agrícola", 4 => "Empresario agrícola",
            5 => "Agricultor industrial", 6 => "Fundador de aldeas", 7 => "Alcalde", 8 => "Constructor de ciudades",
            9 => "Empresario regional", 10 => "Imperio agrícola", _ => progression.Title
        } : progression.Title;

        private string ProgressionUnlockName(FarmUnlock unlock) => spanish ? unlock.Key switch
        {
            "livestock" => "Ganado y cría", "farm_tools" => "Tractor, riego y cultivos avanzados",
            "farm_business" => "Lácteos y venta mayorista", "industry" => "Fábricas avanzadas",
            "village" => "Construcción del asentamiento", "town" => "Servicios del pueblo",
            "city" => "Infraestructura y distritos urbanos", "export" => "Contratos de exportación", _ => unlock.Name
        } : unlock.Name;

        private string ProgressionGoalName(FarmAchievement goal) => spanish ? goal.Key switch
        {
            "first_harvest" => "Primera cosecha", "field_work" => "Trabajo de campo",
            "animal_keeper" => "Cuidado de animales", "production_line" => "Línea de producción",
            "growing_town" => "Pueblo en crecimiento", "trusted_supplier" => "Proveedor de confianza",
            "land_explorer" => "Exploración de terrenos", "farm_steward" => "Cuidado de la granja",
            "daily_harvest" or "weekly_harvest" or "season_harvest" => "Cosecha cultivos",
            "weekly_care" or "season_care" => "Recoge productos de animales o crías",
            "weekly_production" or "season_production" => "Recoge lotes de producción",
            _ => goal.Name
        } : goal.Name;

        private bool HasProgressionUnlock(string key)
        {
            FarmUnlock[] unlocks = farm?.Progression?.Unlocks;
            return unlocks == null || Array.Find(unlocks, entry => entry.Key == key)?.Unlocked != false;
        }

        private void RenderQuestClaim(Button button, string period, FarmSeason quest, bool canAct)
        {
            button.style.display = quest?.Reward > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            button.SetEnabled(canAct && quest?.CanClaim == true);
            if (quest == null) return;
            string spanishPeriod = period == "weekly" ? "semanal" : "diaria";
            button.text = quest.Claimed
                ? Translate($"{char.ToUpperInvariant(period[0])}{period.Substring(1)} reward claimed", $"Recompensa de misión {spanishPeriod} recogida")
                : Translate($"Claim {period} quest reward · {quest.Reward} coins", $"Recoger recompensa de misión {spanishPeriod} · {quest.Reward} monedas");
        }

        private void ClaimRecurringQuest(bool weekly)
        {
            FarmSeason quest = weekly ? farm?.Progression?.Weekly : farm?.Progression?.Daily;
            if (busy || reloadRequired || pending != null || quest?.CanClaim != true) return;
            pending = FarmCommand.ClaimRecurringQuest(farm.Revision, weekly);
            StartCoroutine(Run(pending));
        }

        private void ClaimProgressionReward(bool prestige)
        {
            if (busy || reloadRequired || pending != null || farm?.Progression == null) return;
            if (prestige ? !farm.Progression.CanPrestige : farm.Progression.Season?.CanClaim != true) return;
            pending = prestige ? FarmCommand.ClaimPrestige(farm.Revision) : FarmCommand.ClaimSeason(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private void RefreshFieldCondition()
        {
            double realtime = Time.realtimeSinceStartupAsDouble;
            if (session?.SignedIn != true || busy || reloadRequired || pending != null || farm == null ||
                realtime < nextFieldConditionRefresh) return;

            if (!ConditionNeedsRefresh(farm.Plot) && !ConditionNeedsRefresh(farm.Expansion?.Plot)) return;
            nextFieldConditionRefresh = realtime + 5;
            StartCoroutine(Run(null));
        }

        private bool ConditionNeedsRefresh(FarmPlot field)
        {
            if (field?.Condition == null || field.Condition.Stage == "mature") return false;
            if (RemainingSeconds(field) <= 0) return true;
            return field.Condition.Stage == "germinating" &&
                (farm.ServerTime - field.PlantedAt).TotalSeconds + FarmElapsedSeconds >= 15;
        }

        private void SetPlotSelection(bool selecting, bool both = false)
        {
            if (selecting) selectingTownSite = false;
            if (selecting && (busy || reloadRequired || pending != null || farm?.Expansion?.Owned != true)) return;
            selectingPlot = selecting;
            selectingBothPlots = selecting && both;
            selectedPlotMask = 0;
            dragStartPlot = -1;
            status.text = !selecting ? string.Empty : both
                ? "Tap both fields, or drag from one field to the other."
                : "Tap or click the starter or expansion plot.";
            Render();
        }

        private void SelectPlotFromScene(ClickEvent click)
        {
            if (busy || click.button != 0 || click.target is not VisualElement root ||
                root != click.currentTarget) return;
            if (TrySelectTownSiteInScene(root, click.position) || !selectingPlot) return;
            int index = PlotAt(root, click.position);
            if (index < 0) return;
            if (!selectingBothPlots)
            {
                plotSelector.index = index;
                SetPlotSelection(false);
                return;
            }

            selectedPlotMask ^= 1 << index;
            if (selectedPlotMask == 3) FinishBulkSelection();
            else status.text = selectedPlotMask == 0 ? "Tap both fields."
                : index == 0 ? "Starter selected. Tap the expansion." : "Expansion selected. Tap the starter.";
        }

        private void BeginPlotDrag(PointerDownEvent pointer)
        {
            if (!selectingBothPlots || busy || pointer.pointerType != PointerType.mouse || pointer.button != 0 ||
                pointer.target is not VisualElement root || root != pointer.currentTarget) return;
            dragStartPlot = PlotAt(root, pointer.position);
        }

        private void FinishPlotDrag(PointerUpEvent pointer)
        {
            int start = dragStartPlot;
            dragStartPlot = -1;
            if (!selectingBothPlots || busy || start < 0 || pointer.pointerType != PointerType.mouse ||
                pointer.button != 0 || pointer.target is not VisualElement root || root != pointer.currentTarget) return;
            int end = PlotAt(root, pointer.position);
            if (end >= 0 && end != start) FinishBulkSelection();
        }

        private void FinishBulkSelection()
        {
            SetPlotSelection(false);
            status.text = CanWorkBothPlots(true) ? "Both fields selected. Harvest both when ready."
                : farm.Plot == null && farm.Expansion.Plot == null ? "Both fields selected. Choose a crop to plant."
                : "Both fields selected. Bulk actions require two empty or two mature fields.";
        }

        private int PlotAt(VisualElement root, Vector2 point)
        {
            Rect bounds = root.worldBound;
            if (!bounds.Contains(point) || bounds.width <= 0 || bounds.height <= 0) return -1;
            Ray ray = plotCamera.ViewportPointToRay(new Vector3(
                (point.x - bounds.xMin) / bounds.width, 1 - (point.y - bounds.yMin) / bounds.height, 0));
            bool starterHit = starterPlotCollider.Raycast(ray, out RaycastHit starter, plotCamera.farClipPlane);
            bool expansionHit = expansionPlotCollider.Raycast(ray, out RaycastHit expansion, plotCamera.farClipPlane);
            if (!starterHit && !expansionHit) return -1;
            return expansionHit && (!starterHit || expansion.distance < starter.distance) ? 1 : 0;
        }

        private void RenderCropVisual(GameObject marker, PlotCropVisual visual, FarmPlot crop)
        {
            if (marker == null) return;
            marker.SetActive(crop != null);
            if (crop == null || visual == null) return;

            visual.Show(crop.Crop, CropGrowth(crop, RemainingSeconds(crop)));
        }

        private static float CropGrowth(FarmPlot crop, double remaining)
        {
            double duration = (crop.ReadyAt - crop.PlantedAt).TotalSeconds;
            return duration > 0 ? Mathf.Clamp01((float)(1 - remaining / duration)) : 1;
        }

        private int SeedPrice(string crop)
        {
            var prices = farm?.CropSeedPrices;
            return prices != null && prices.TryGetValue(crop, out int price) ? price : 0;
        }

        private void RenderCropDetails(bool emptyPlot, string crop)
        {
            var durations = farm?.CropGrowthMilliseconds;
            if (!emptyPlot || durations == null || !durations.TryGetValue(crop, out int milliseconds) || milliseconds <= 0)
            {
                cropDetails.style.display = DisplayStyle.None;
                return;
            }

            int price = farm.Market?.SellPrices?.Count(crop) ?? 0;
            double seconds = milliseconds / 1000.0;
            if (farm.Tractor?.Owned == true) seconds *= (100 - farm.Tractor.ReductionPercent) / 100.0;
            string forecast = $"Grows in {Math.Ceiling(seconds)}s";
            cropDetails.text = price > 0 ? $"{forecast} · {price} coins per unit" : forecast;
            int? nutrients = ExpansionSelected ? farm.Soil?.Expansion : farm.Soil?.Starter;
            if (nutrients.HasValue) cropDetails.text += $" · Soil nutrients {nutrients}% · Base yield 1";
            if (farm.CropBiomeGrowthPercent != null && farm.CropBiomeGrowthPercent.TryGetValue(crop, out int growthPercent))
            {
                string change = growthPercent < 100 ? "shorter" : "longer";
                cropDetails.text += $" · {farm.CropBiome} · {Math.Abs(100 - growthPercent)}% {change} growth time";
            }
            cropDetails.style.display = DisplayStyle.Flex;
        }

        private static string PlotStatus(FarmPlot crop, double remaining)
        {
            if (crop == null) return "Empty plot";
            string name = CropLabel(crop.Crop);
            return remaining > 0 ? $"{name} · Ready in {Math.Ceiling(remaining)}s" : $"{name} · Ready to harvest";
        }

        private string FarmHint(double remaining)
        {
            if (NeedsStarterParcel && !busy && pending == null)
                return Translate("Use your starter voucher to buy your first plot.", "Usa tu vale inicial para comprar tu primera parcela.");
            if (busy || reloadRequired || pending != null || NeedsStarterParcel || farm?.Expansion == null)
                return string.Empty;
            if (farm.Expansion.Owned)
            {
                FarmPlot selected = SelectedPlot;
                if (selected?.Condition?.PestActive == true && RemainingSeconds(selected) > 0)
                    return Translate("Treat pests before maturity to improve crop health.", "Trata las plagas antes de que el cultivo madure.");
                if (selected != null && string.IsNullOrEmpty(selected.QueuedCrop) && farm.FieldQueueEnabled)
                    return Translate("Choose a different crop for the queue. Rotating crops helps restore nutrients.", "Pon un cultivo distinto en la cola. La rotación ayuda a recuperar nutrientes.");
                if (farm.Tractor?.Owned == false && (farm.Wallet?.Coins ?? 0) >= farm.Tractor.Price)
                    return Translate("Buy a tractor to shorten future growth cycles on both fields.", "Compra un tractor para reducir el tiempo de crecimiento en ambos campos.");
                return string.Empty;
            }
            if (farm.Wallet != null && farm.Wallet.Coins >= farm.Expansion.Price)
                return Translate("Buy the expansion to unlock a second plot.", "Compra la ampliación para desbloquear una segunda parcela.");
            if (farm.Plot != null && remaining <= 0)
                return Translate("Harvest the crop to add it to your inventory.", "Cosecha el cultivo para añadirlo a tu inventario.");

            int coinsNeeded = farm.Expansion.Price - (farm.Wallet?.Coins ?? 0);
            if (farm.Inventory.Wheat > 0 || farm.Inventory.Count("corn") > 0 || farm.Inventory.Count("rice") > 0)
                return Translate($"Sell crops in the market. You need {coinsNeeded} more coins for the expansion.",
                    $"Vende tus cultivos en el mercado. Te faltan {coinsNeeded} monedas para la ampliación.");
            if (farm.Plot == null) return Translate("Plant and water rice to earn enough for the expansion from one harvest.", "Siembra y riega arroz para poder pagar la ampliación con una cosecha.");
            return Translate("Your crop keeps growing while you're away.", "Tu cultivo sigue creciendo mientras no estás.");
        }

        private void BuyParcel()
        {
            if (busy || reloadRequired || pending != null || NeedsStarterParcel || farm?.Expansion == null ||
                farm.Expansion.Owned || farm.Wallet == null || farm.Wallet.Coins < farm.Expansion.Price) return;

            pending = FarmCommand.BuyParcel(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private void SellCrop(string crop)
        {
            if (busy || reloadRequired || pending != null || farm?.Market == null ||
                farm.Inventory.Count(crop) < 1 || farm.Market.SellPrices.Count(crop) < 1) return;

            pending = FarmCommand.Sell(farm.Revision, crop);
            StartCoroutine(Run(pending));
        }

        private void RenderCropCare(FarmPlot selected, double remaining)
        {
            cropCare.style.display = selected != null ? DisplayStyle.Flex : DisplayStyle.None;
            bool growing = selected != null && remaining > 0;
            waterCrop.style.display = growing && !selected.Watered ? DisplayStyle.Flex : DisplayStyle.None;
            fertilizeCrop.style.display = growing && !selected.Fertilized ? DisplayStyle.Flex : DisplayStyle.None;
            bool canTend = !busy && !reloadRequired && pending == null;
            treatPests.style.display = growing && selected.Condition?.PestActive == true
                ? DisplayStyle.Flex : DisplayStyle.None;
            treatPests.SetEnabled(canTend);
            waterCrop.SetEnabled(canTend);
            fertilizeCrop.SetEnabled(canTend);
            if (selected != null)
            {
                string water = selected.Watered ? "watered" : "unwatered";
                string soil = selected.Fertilized ? "fertilized" : "unfertilized";
                string details = $"Crop care: {water} · Soil: {soil} · Expected yield: {selected.ExpectedYield}";
                FieldCondition condition = selected.Condition;
                if (condition != null)
                {
                    details += $" · {condition.Season} · {condition.Stage} · Nutrients {condition.Nutrients}%";
                    details += $" · Health {condition.Health}% · {condition.Quality} quality";
                    if (condition.PestActive) details += " · Pests present";
                }
                if (selected.Rotated) details += " · Rotated crop";
                if (cropCare.text != details) cropCare.text = details;
            }
        }

        private bool CanWorkBothPlots(bool harvest)
        {
            if (busy || reloadRequired || pending != null || farm?.BulkFieldsEnabled != true ||
                NeedsStarterParcel || farm.Expansion?.Owned != true) return false;
            FarmPlot starter = farm.Plot;
            FarmPlot expansion = farm.Expansion.Plot;
            return harvest ? starter != null && expansion != null &&
                RemainingSeconds(starter) <= 0 && RemainingSeconds(expansion) <= 0
                : starter == null && expansion == null &&
                    (farm.Wallet?.Coins ?? 0) >= 2 * SeedPrice(cropSelector.value.ToLowerInvariant());
        }

        private void WorkBothPlots(bool harvest)
        {
            if (!CanWorkBothPlots(harvest)) return;
            string crop = harvest ? null : cropSelector.value.ToLowerInvariant();
            pending = FarmCommand.WorkBothPlots(farm.Revision, crop);
            StartCoroutine(Run(pending));
        }

        private void SubmitCropQueue(bool clear)
        {
            FarmPlot plot = SelectedPlot;
            if (busy || reloadRequired || pending != null || farm?.FieldQueueEnabled != true || plot == null) return;
            string crop = clear ? null : cropSelector.value.ToLowerInvariant();
            if (crop == plot.QueuedCrop) return;

            pending = FarmCommand.SetCropQueue(farm.Revision, crop, ExpansionSelected);
            StartCoroutine(Run(pending));
        }

        private bool CanInstallIrrigation()
        {
            var irrigation = farm?.Irrigation;
            return irrigation != null && farm.Wallet != null && !NeedsStarterParcel && HasProgressionUnlock("farm_tools") &&
                !(ExpansionSelected ? irrigation.Expansion : irrigation.Starter) &&
                farm.Wallet.Coins >= irrigation.Price && !busy && !reloadRequired && pending == null;
        }

        private void InstallSelectedIrrigation()
        {
            if (!CanInstallIrrigation()) return;
            pending = FarmCommand.InstallIrrigation(farm.Revision, ExpansionSelected);
            StartCoroutine(Run(pending));
        }

        private bool CanHireFarmhand()
        {
            FarmhandOffer offer = farm?.Farmhand;
            FarmPlot selected = SelectedPlot;
            return !busy && !reloadRequired && pending == null && offer?.Unlocked == true &&
                selected != null && !selected.FarmhandUsed && RemainingSeconds(selected) > 0 &&
                (farm.Wallet?.Coins ?? 0) >= offer.Price;
        }

        private void HireSelectedFarmhand()
        {
            if (!CanHireFarmhand()) return;
            pending = FarmCommand.HireFarmhand(farm.Revision, ExpansionSelected);
            StartCoroutine(Run(pending));
        }

        private bool CanBuyTractor()
        {
            FarmTractor tractor = farm?.Tractor;
            return !busy && !reloadRequired && pending == null && HasProgressionUnlock("farm_tools") && tractor?.Unlocked == true &&
                !tractor.Owned && (farm.Wallet?.Coins ?? 0) >= tractor.Price;
        }

        private void BuyFarmTractor()
        {
            if (!CanBuyTractor()) return;
            pending = FarmCommand.BuyTractor(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private void TreatSelectedPests()
        {
            FarmPlot selected = SelectedPlot;
            if (busy || reloadRequired || pending != null || selected?.Condition?.PestActive != true ||
                RemainingSeconds(selected) <= 0) return;

            pending = FarmCommand.TreatPests(farm.Revision, ExpansionSelected);
            StartCoroutine(Run(pending));
        }

        private void TendCrop(bool water)
        {
            FarmPlot selected = SelectedPlot;
            if (busy || reloadRequired || pending != null || selected == null || RemainingSeconds(selected) <= 0 ||
                (water ? selected.Watered : selected.Fertilized)) return;

            pending = FarmCommand.TendCrop(farm.Revision, water, ExpansionSelected);
            StartCoroutine(Run(pending));
        }

        private void SubmitAction()
        {
            if (busy || farm == null || (reloadRequired && pending == null) ||
                (pending == null && RemainingSeconds(SelectedPlot) > 0)) return;

            bool retry = pending != null;
            pending ??= NeedsStarterParcel ? FarmCommand.BuyStarterParcel(farm.Revision)
                : SelectedPlot == null
                ? FarmCommand.Plant(farm.Revision, farm.Inventory.HasCropVariety ? cropSelector.value.ToLowerInvariant() : null,
                    ExpansionSelected)
                : FarmCommand.Harvest(farm.Revision, ExpansionSelected);
            StartCoroutine(Run(pending, retry));
        }

        private void RefreshCropChoices()
        {
            var durations = farm?.CropGrowthMilliseconds;
            if (ReferenceEquals(displayedCropDurations, durations)) return;
            displayedCropDurations = durations;
            var choices = new List<string>();
            foreach (string crop in FarmInventory.CropCodes)
            {
                if (!HasProgressionUnlock("farm_tools") && (crop == "barley" || crop == "soybean" ||
                    crop == "cotton" || crop == "sugarcane" || crop == "fruit")) continue;
                if (durations == null ? crop == "wheat" || crop == "corn" || crop == "rice" : durations.ContainsKey(crop))
                    choices.Add(CropLabel(crop));
            }
            if (choices.Count == 0) choices.Add("Wheat");
            string current = cropSelector.value;
            cropSelector.choices = choices;
            cropSelector.SetValueWithoutNotify(choices.Contains(current) ? current : choices[0]);
        }

        private void RenderWarehouse()
        {
            warehouse.style.display = farm == null ? DisplayStyle.None : DisplayStyle.Flex;
            inventorySummary.style.display = warehouse.style.display;
            if (farm == null || ReferenceEquals(farm, warehouseState)) return;

            warehouseState = farm;
            inventorySummary.text = farm.Inventory.HasCropVariety
                ? $"Wheat {farm.Inventory.Wheat:N0} · Corn {farm.Inventory.Corn.GetValueOrDefault():N0} · Rice {farm.Inventory.Rice.GetValueOrDefault():N0}"
                : $"Wheat {farm.Inventory.Wheat:N0}";
            warehouseStock.Clear();
            AddWarehouseGroup(Translate("Crops", "Cultivos"), FarmInventory.CropCodes);
            AddWarehouseGroup(Translate("Animal products", "Productos ganaderos"), new[] { "milk", "eggs", "wool", "meat" });
            AddWarehouseGroup(Translate("Mill and bakery", "Molino y panadería"), new[] { "flour", "bread" });

            FarmIndustry industry = farm.Industry;
            if (industry?.Stock == null) return;

            warehouseStock.Add(new Label(Translate("Factory products", "Productos de fábrica")));
            bool hasFactoryStock = false;
            foreach (var item in industry.Stock)
            {
                if (item.Value <= 0) continue;
                hasFactoryStock = true;
                string description = $"{ProductName(item.Key)} · {item.Value:N0}";
                if (industry.Freshness != null && industry.Freshness.TryGetValue(item.Key, out DateTimeOffset expiry))
                    description += $" · Next lot expires {expiry.UtcDateTime:MMM d HH:mm} UTC";
                warehouseStock.Add(new Label(description) { style = { whiteSpace = WhiteSpace.Normal } });
            }
            if (!hasFactoryStock) warehouseStock.Add(new Label(Translate("No factory products in stock.", "No hay productos de fábrica en existencias.")));
        }

        private void AddWarehouseGroup(string title, IEnumerable<string> products)
        {
            warehouseStock.Add(new Label(title));
            bool hasStock = false;
            foreach (string product in products)
            {
                int count = farm.Inventory.Count(product);
                if (count <= 0) continue;
                hasStock = true;
                warehouseStock.Add(new Label($"{ProductName(product)} · {count:N0}"));
            }
            if (!hasStock) warehouseStock.Add(new Label(Translate("No items in stock.", "No hay existencias.")));
        }

        private static string CropLabel(string crop) => string.IsNullOrEmpty(crop)
            ? "Wheat" : char.ToUpperInvariant(crop[0]) + crop.Substring(1);

        private IEnumerator Run(FarmCommand command, bool retry = false, bool showReturnSummary = false)
        {
            if (busy || !session.SignedIn) yield break;
            busy = true;
            nextFarmRefresh = null;
            status.text = command == null ? "Refreshing farm…" : "Saving action…";
            Render();

            FarmResult result = null;
            yield return Request(command, false, value => result = value);
            if (result?.StatusCode == 401)
            {
                result = null;
                yield return Request(command, true, value => result = value);
            }

            if (retry && result?.Succeeded == true)
            {
                // A replay returns the original receipt. Keep the last confirmed view until an authoritative read arrives.
                pending = null;
                reloadRequired = true;
                FarmResult latest = null;
                yield return Request(null, false, value => latest = value);
                if (latest?.Succeeded == true)
                {
                    ApplyState(latest.State);
                    status.text = "Farm saved.";
                }
                else
                {
                    RequireFarmRefresh(latest);
                    status.text = "Action saved. Refresh to load the current farm.";
                }
            }
            else if (result?.State != null)
            {
                pending = null;
                ApplyState(result.State);
                if (result.Succeeded) ShowFarmReturn(showReturnSummary ? result.State.ReturnSummary : null);
                status.text = result.Succeeded
                    ? (command == null ? string.Empty : "Farm saved.")
                    : ConflictMessage(result.Code);
            }
            else
            {
                RequireFarmRefresh(result);
                status.text = result == null || result.StatusCode == 401
                    ? "Could not verify your session. Retry or sign in again."
                    : command == null ? "Could not load the farm. Refresh to try again."
                    : "Could not confirm the action. Retry to check whether it saved.";
            }

            if (command != null && result?.Succeeded == true) PlaySaveCue();
            busy = false;
            Render();
            if (refreshOnResume)
            {
                refreshOnResume = false;
                RefreshOnResume();
            }
        }

        private void RequireFarmRefresh(FarmResult result)
        {
            reloadRequired = true;
            SetSupportReference(result?.SupportReference);
            long code = result?.StatusCode ?? 0;
            if (pending == null && (code == 0 || code == 408 || code == 429 || (code >= 500 && code < 600)))
                nextFarmRefresh = Time.realtimeSinceStartupAsDouble + 15;
        }

        private void RefreshDisconnectedFarm()
        {
            if (busy || pending != null || session?.SignedIn != true || !nextFarmRefresh.HasValue ||
                Time.realtimeSinceStartupAsDouble < nextFarmRefresh.Value) return;

            StartCoroutine(Run(null));
        }

        private IEnumerator Request(FarmCommand command, bool refreshToken, Action<FarmResult> complete)
        {
            string token = null;
            yield return session.GetToken(refreshToken, value => token = value);
            if (token == null) yield break;
            yield return command == null ? api.Load(token, complete) : api.Submit(command, token, complete);
        }

        private IEnumerator ReportFarmOpened()
        {
            string platform = Application.platform switch
            {
                RuntimePlatform.WebGLPlayer => "web",
                RuntimePlatform.Android => "android",
                RuntimePlatform.IPhonePlayer => "ios",
                _ => null,
            };
            if (platform == null) yield break;

            string token = null;
            yield return session.GetToken(false, value => token = value);
            if (token != null && session.SignedIn && PlayerPrefs.GetInt(AnalyticsPreference, 0) != 0)
                yield return api.ReportFarmOpened(token, platform);
        }

        private void ShowFarmReturn(FarmReturnSummary summary)
        {
            if (farmReturnPanel == null) return;
            var items = new List<string>();
            if (summary != null)
            {
                if (summary.Crops > 0) items.Add($"Plots ready to harvest: {summary.Crops}");
                if (summary.AnimalProducts > 0) items.Add($"Animals with products ready: {summary.AnimalProducts}");
                if (summary.Offspring) items.Add("Offspring ready to collect");
                if (summary.Flour) items.Add("Flour ready to collect");
                if (summary.Shellfish) items.Add(Translate("Shellfish ready to harvest", "Mariscos listos para cosechar"));
                if (summary.FactoryBatches > 0) items.Add($"Factory batches ready: {summary.FactoryBatches}");
                if (summary.BreadBatches > 0) items.Add($"Bread batches ready: {summary.BreadBatches}");
                if (summary.TreatablePlots > 0) items.Add($"Growing fields with active pests: {summary.TreatablePlots}");
                if (summary.OfflineExpenses > 0) items.Add($"Expenses while away: {summary.OfflineExpenses} coins");
                if (summary.BreadStorageFull) items.Add("Free bread storage before collecting.");
            }
            farmReturnDetails.text = string.Join("\n", items);
            farmReturnPanel.style.display = items.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ApplyState(FarmState state)
        {
            farm = state;
            if (!reportedFarmOpened && PlayerPrefs.GetInt(AnalyticsPreference, 0) != 0)
            {
                reportedFarmOpened = true;
                StartCoroutine(ReportFarmOpened());
            }
            SetSupportReference(null);
            receivedAt = Time.realtimeSinceStartupAsDouble;
            nextTownOrderRefresh = 0;
            nextFarmRefresh = null;
            reloadRequired = false;
        }

        private string ConflictMessage(string code)
        {
            return code switch
            {
                "stale_revision" => Translate("The farm changed on another device. The latest state is shown.", "La granja cambió en otro dispositivo. Se muestra el estado más reciente."),
                "crop_already_tended" => Translate("This crop already received that treatment.", "Este cultivo ya recibió ese tratamiento."),
                "tractor_owned" => Translate("Your farm already owns a tractor.", "Tu granja ya tiene un tractor."),
                "no_active_pests" => Translate("There are no active pests on this crop.", "Este cultivo no tiene plagas activas."),
                "farmhand_unavailable" => Translate("Buy the expansion to unlock farmhands.", "Compra la ampliación para desbloquear ayudantes."),
                "farmhand_used" => Translate("A farmhand already tended this crop.", "Un ayudante ya atendió este cultivo."),
                "crop_already_mature" => Translate("This crop is ready. Harvest it to continue.", "El cultivo está listo. Coséchalo para continuar."),
                "crop_not_ready" => Translate("The crop is still growing.", "El cultivo todavía está creciendo."),
                "irrigation_already_installed" => Translate("This plot already has irrigation.", "Esta parcela ya tiene riego."),
                "plot_occupied" => Translate("This plot already has a crop.", "Ya hay un cultivo en esta parcela."),
                "plot_queue_empty" => Translate("This plot has no queued crop.", "Esta parcela no tiene cultivos en cola."),
                "plot_queue_unchanged" => Translate("This crop is already queued.", "Este cultivo ya está en cola."),
                "plot_empty" => Translate("There is no crop to harvest.", "No hay cultivos para cosechar."),
                "insufficient_crop" => Translate("There is no stock left to sell.", "No quedan existencias para vender."),
                "insufficient_coins" => Translate("Earn more coins by selling crops.", "Vende cultivos para ganar más monedas."),
                "parcel_already_owned" => Translate("That parcel is already owned.", "Ya tienes esa parcela."),
                "world_parcel_disconnected" => Translate("Choose a parcel connected to your farm or owned land.", "Elige una parcela conectada a tu granja o a terrenos de tu propiedad."),
                "world_parcel_unavailable" => Translate("This parcel is unavailable. Check the terrain and own the farm expansion first.", "Esta parcela no está disponible. Revisa el terreno y compra primero la ampliación."),
                "parcel_not_owned" => Translate("Buy the parcel before planting there.", "Compra la parcela antes de sembrar."),
                "animal_treatment_unneeded" => Translate("This animal does not need treatment.", "Este animal no necesita tratamiento."),
                "animal_housing_full" => Translate("The shelter for this species is full.", "El refugio de esta especie está lleno."),
                "factory_requires_expansion" => Translate("Buy the expansion to build a factory.", "Compra la ampliación para construir una fábrica."),
                "factory_dependency_required" => Translate("Build the required facilities first.", "Construye primero las instalaciones necesarias."),
                "factory_needs_maintenance" => Translate("Service the factory before starting another batch.", "Haz el mantenimiento de la fábrica antes de iniciar otro lote."),
                "factory_upgrade_max" => Translate("This factory is already at its maximum tier.", "Esta fábrica ya alcanzó el nivel máximo."),
                "factory_queue_full" => Translate("Collect a factory batch to free a queue slot.", "Recoge un lote para liberar un espacio en la cola."),
                "factory_queue_paused" => Translate("Resume production before using this factory action.", "Reanuda la producción para realizar esta acción."),
                "factory_queue_not_paused" => Translate("This factory is already running.", "Esta fábrica ya está en funcionamiento."),
                "factory_no_active_batch" => Translate("There is no active batch for this action.", "No hay ningún lote activo para esta acción."),
                "factory_batch_already_boosted" => Translate("The active batch has already been boosted.", "El lote activo ya se ha acelerado."),
                "factory_batch_not_cancellable" => Translate("Only a queued batch that has not started can be cancelled.", "Solo puedes cancelar un lote que aún no haya empezado."),
                "factory_batch_not_ready" => Translate("The next factory batch is still processing.", "El siguiente lote todavía está en producción."),
                "factory_storage_full" => Translate("Sell factory goods to free storage.", "Vende productos de fábrica para liberar espacio."),
                "factory_stock_empty" => Translate("That factory product is out of stock.", "No quedan existencias de ese producto."),
                "processor_owned" => Translate("The farm already has a meat processor.", "La granja ya tiene una planta de procesamiento de carne."),
                "processor_required" => Translate("Build a meat processor to use this action.", "Construye una planta de procesamiento de carne para realizar esta acción."),
                "animal_processing_busy" => Translate("Finish this animal’s production or breeding cycle first.", "Termina primero el ciclo de producción o cría del animal."),
                "hatchery_owned" => Translate("The farm already has a hatchery.", "La granja ya tiene una incubadora."),
                "hatchery_required" => Translate("Build a hatchery to use this action.", "Construye una incubadora para realizar esta acción."),
                "poultry_feed_full" => Translate("Wait for poultry to use some prepared feed.", "Espera a que las aves consuman parte del alimento preparado."),
                "animal_facility_required" => Translate("Buy the farm expansion to house this species.", "Compra la ampliación para alojar a esta especie."),
                "livestock_capacity" => Translate("The livestock pen is full.", "El corral está lleno."),
                "animal_not_mature" => Translate("Wait for the animal to mature before feeding it for production.", "Espera a que el animal madure antes de alimentarlo para la producción."),
                "insufficient_animal_product" => Translate("There is not enough livestock product for this action.", "No hay suficientes productos ganaderos para esta acción."),
                "animal_not_owned" => Translate("That animal is unavailable.", "Ese animal no está disponible."),
                "animal_already_watered" => Translate("This animal already received water for this cycle.", "Este animal ya recibió agua en este ciclo."),
                "animal_product_ready" => Translate("Collect the product before starting another cycle.", "Recoge el producto antes de iniciar otro ciclo."),
                "animal_already_fed" => Translate("Collect its product before feeding again.", "Recoge el producto antes de volver a alimentar al animal."),
                "animal_not_fed" => Translate("Feed the animal to start production.", "Alimenta al animal para iniciar la producción."),
                "product_not_ready" => Translate("The product is still in progress.", "El producto aún está en preparación."),
                "invalid_breeding_pair" => Translate("Choose unrelated adults of the same species and opposite sexes.", "Elige adultos de la misma especie, de distinto sexo y sin parentesco."),
                "breeding_in_progress" => Translate("A breeding timer is already running.", "Ya hay una cría en curso."),
                "breeding_not_started" => Translate("Start breeding before collecting an offspring.", "Inicia la cría antes de recoger una descendencia."),
                "offspring_not_ready" => Translate("The offspring is still in progress.", "La cría aún no está lista."),
                "bakery_requires_mill" => Translate("Build a grain mill before buying the bakery.", "Construye un molino antes de comprar la panadería."),
                "bakery_already_owned" => Translate("The bakery is already owned.", "Ya tienes la panadería."),
                "bakery_not_owned" => Translate("Buy the bakery first.", "Compra primero la panadería."),
                "bakery_queue_full" => Translate("The bakery already has two scheduled loaves.", "La panadería ya tiene dos panes programados."),
                "bakery_busy" => Translate("Collect the current loaf before starting another batch.", "Recoge el pan actual antes de iniciar otro lote."),
                "bakery_idle" => Translate("Start baking first.", "Empieza a hornear primero."),
                "bakery_ingredients" => Translate("Make flour and collect milk and eggs before baking.", "Prepara harina y recoge leche y huevos antes de hornear."),
                "bread_storage_full" => Translate("Free bread storage space or buy the upgrade.", "Libera espacio en el almacén de pan o amplíalo."),
                "bakery_storage_already_upgraded" => Translate("Bread storage is already upgraded.", "El almacén de pan ya se ha ampliado."),
                "bread_not_ready" => Translate("The bread is still baking.", "El pan todavía se está horneando."),
                "insufficient_bread" => Translate("There is no bread left to sell.", "No queda pan para vender."),
                "mill_already_owned" => Translate("The grain mill is already owned.", "Ya tienes el molino."),
                "mill_not_owned" => Translate("Buy the grain mill first.", "Compra primero el molino."),
                "mill_busy" => Translate("Collect the current batch before starting another.", "Recoge el lote actual antes de iniciar otro."),
                "mill_idle" => Translate("Start a wheat batch first.", "Inicia primero un lote de trigo."),
                "flour_not_ready" => Translate("The flour is still in progress.", "La harina aún está en preparación."),
                "insufficient_flour" => Translate("There is no flour left to sell.", "No queda harina para vender."),
                "town_requires_expansion" => Translate("Buy the farm expansion before building.", "Compra la ampliación de la granja antes de construir."),
                "town_requires_road" => Translate("Build a road before adding this building.", "Construye una carretera antes de añadir este edificio."),
                "town_requires_road_extension" => Translate("Build the road extension before adding rowhouses.", "Amplía la carretera antes de añadir casas adosadas."),
                "town_requires_utilities" => Translate("Add enough water, power, and wastewater capacity for more homes.", "Aumenta la capacidad de agua, electricidad y saneamiento para añadir viviendas."),
                "town_requires_clinic" => Translate("Build a clinic before adding a hospital.", "Construye una clínica antes de añadir un hospital."),
                "town_staff_full" => Translate("All staffing slots are filled.", "Todos los puestos de personal están ocupados."),
                "town_staff_empty" => Translate("No residents are assigned to this building.", "No hay residentes asignados a este edificio."),
                "town_staff_unavailable" => Translate("No residents are available for service staffing.", "No hay residentes disponibles para asignar al servicio."),
                "town_service_not_found" => Translate("This service building cannot be upgraded.", "No se puede mejorar este edificio de servicios."),
                "town_service_max_tier" => Translate("This service building is already fully upgraded.", "Este edificio de servicios ya tiene el nivel máximo."),
                "town_requires_cottage" => Translate("Build a cottage before adding this building.", "Construye una casa de campo antes de añadir este edificio."),
                "town_requires_building" => Translate("Build the required settlement facility first.", "Construye primero la instalación necesaria del asentamiento."),
                "coast_required" => Translate("Own a starter parcel in a coastal world to use this activity.", "Compra una parcela inicial en un mundo costero para usar esta actividad."),
                "coastal_storm" => Translate("The coast is closed during the storm.", "La costa está cerrada durante la tormenta."),
                "fishing_limit" => Translate("You have already fished today. Return after midnight UTC.", "Ya pescaste hoy. Vuelve después de medianoche UTC."),
                "shellfish_farm_owned" => Translate("You already own a shellfish farm.", "Ya tienes una granja de mariscos."),
                "shellfish_farm_required" => Translate("Build a shellfish farm first.", "Construye primero una granja de mariscos."),
                "shellfish_in_progress" => Translate("Harvest the current batch before seeding another.", "Cosecha el lote actual antes de sembrar otro."),
                "shellfish_not_ready" => Translate("The shellfish are still growing.", "Los mariscos aún están creciendo."),
                "town_site_required" => Translate("Choose a vacant construction site.", "Elige un terreno de construcción libre."),
                "town_site_invalid" => Translate("This building requires a different zone.", "Este edificio requiere otro tipo de zona."),
                "town_site_occupied" => Translate("The construction site is already occupied.", "El terreno de construcción ya está ocupado."),
                "town_site_disconnected" => Translate("Build a bridge to reach the east district.", "Construye un puente para llegar al distrito este."),
                "city_budget_already_paid" => Translate("City services are funded for this week.", "Los servicios de la ciudad ya están financiados esta semana."),
                "progression_locked" => Translate("Check Farm progression for this feature’s required level.", "Consulta el progreso de la granja para ver el nivel requerido."),
                "quest_not_ready" => Translate("Complete the quest goals first.", "Completa primero los objetivos de la misión."),
                "quest_already_claimed" => Translate("This quest reward was already claimed.", "Ya se recogió la recompensa de esta misión."),
                "season_not_ready" => Translate("Complete the seasonal goals first.", "Completa primero los objetivos de temporada."),
                "season_already_claimed" => Translate("The season reward has already been claimed.", "Ya se recogió la recompensa de temporada."),
                "prestige_not_ready" => Translate("Earn more XP before claiming prestige.", "Gana más experiencia antes de obtener prestigio."),
                "town_requires_residents" => Translate("The settlement needs more residents for this building.", "El asentamiento necesita más residentes para este edificio."),
                "town_building_limit" => Translate("This building type has reached its limit.", "Ya se alcanzó el límite de este tipo de edificio."),
                "town_order_expired" => Translate("The order date changed. The latest offers are shown.", "Cambió la fecha del pedido. Se muestran las ofertas más recientes."),
                "town_order_locked" => Translate("More residents are needed for this order.", "Se necesitan más residentes para este pedido."),
                "town_order_cancelled" => Translate("This order was cancelled for today.", "Este pedido se canceló por hoy."),
                "town_order_fulfilled" => Translate("This order was already filled today.", "Este pedido ya se completó hoy."),
                "town_order_stock" => Translate("There is not enough stock for this order.", "No hay suficientes existencias para este pedido."),
                _ => Translate("The action was rejected. The latest farm state is shown.", "La acción se rechazó. Se muestra el estado más reciente de la granja."),
            };
        }
    }
}
