using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace bmp_2_panel;

public partial class MainWindow
{
    private string _currentMode = "";

    private List<TutorialStep> _currentTutorial = new List<TutorialStep>();
    private int _tutorialStepIndex;

    private readonly Dictionary<string, bool> _capStates = new Dictionary<string, bool>();
    private readonly BitmapImage _imgCapClose = new(new Uri("/bmp_2_panel;component/assets/buttons/cap_close.png", UriKind.Relative));
    private readonly BitmapImage _imgCapClose1B = new(new Uri("/bmp_2_panel;component/assets/buttons/cap_close_1b.png", UriKind.Relative));
    private readonly BitmapImage _imgCapClose2B = new(new Uri("/bmp_2_panel;component/assets/buttons/cap_close_2b.png", UriKind.Relative));
    private readonly BitmapImage _imgCapOpen = new(new Uri("/bmp_2_panel;component/assets/buttons/cap_open.png", UriKind.Relative));
    private readonly BitmapImage _imgCapPressed = new(new Uri("/bmp_2_panel;component/assets/buttons/cap_pressed.png", UriKind.Relative));

    private readonly BitmapImage _imgGreenOff = new(new Uri("/bmp_2_panel;component/assets/lights/green.png", UriKind.Relative));
    private readonly BitmapImage _imgGreenBright = new(new Uri("/bmp_2_panel;component/assets/lights/green_bright.png", UriKind.Relative));
    private readonly BitmapImage _imgRedOff = new(new Uri("/bmp_2_panel;component/assets/lights/red.png", UriKind.Relative));
    private readonly BitmapImage _imgRedBright = new(new Uri("/bmp_2_panel;component/assets/lights/red_bright.png", UriKind.Relative));

    private FrameworkElement? _activeKnob;
    private Point _lastKnobMousePos;
    private double _accumulatedRotation = 0; // Переменная для отслеживания степени "откручивания"

    private class TutorialStep
    {
        public string TargetControlName { get; set; } = "";
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Description { get; set; } = "";
        public string DefaultVisualKey { get; set; } = "gear";
    }

    private readonly Dictionary<string, (string ResourcePath, string Caption)> _visualAssets = new()
    {
        { "gear", ("/bmp_2_panel;component/assets/photos/visual_gear_lever.png", "Кулиса КПП (15), стояночный тормоз (17) и ручная подача топлива (18) — Рис. 4 ТО и ИЭ") },
        { "pedals", ("/bmp_2_panel;component/assets/photos/visual_pedals.png", "Педальный узел мехвода: главный фрикцион (сцепление), тормоз и педаль подачи топлива") },
        { "air", ("/bmp_2_panel;component/assets/photos/visual_air_cylinder.png", "Пневмосистема: баллон со сжатым воздухом (150 кгс/см²) и пусковой вентиль") },
        { "fuel", ("/bmp_2_panel;component/assets/photos/visual_fuel_valve.png", "Топливная система: кран питания топливом (25) и кран подогревателя (23) на перегородке МТО") },
        { "cockpit", ("/bmp_2_panel;component/assets/photos/visual_cockpit_overview.png", "Общий вид отделения управления: приборный щиток, штурвал и рукоятка ручного газа") },
        { "scheme", ("/bmp_2_panel;component/assets/photos/visual_driver_scheme.png", "Рис. 4. Общая схема размещения оборудования отделения управления (ТО и ИЭ БМП-2)") }
    };

    private string _currentVisualKey = "gear";

    private void SelectInstructionVisual(string key)
    {
        if (string.IsNullOrEmpty(key) || !_visualAssets.TryGetValue(key, out var visualInfo))
        {
            key = "scheme";
            visualInfo = _visualAssets[key];
        }

        _currentVisualKey = key;
        try
        {
            ImgInstructionVisual.Source = new BitmapImage(new Uri(visualInfo.ResourcePath, UriKind.Relative));
            TxtInstructionCaption.Text = visualInfo.Caption;
        }
        catch
        {
            // Fallback in case of unexpected load issue
        }

        UpdateVisualTabHighlight();
    }

    private void UpdateVisualTabHighlight()
    {
        Button?[] tabs = { BtnTabGear, BtnTabPedals, BtnTabAir, BtnTabFuel, BtnTabCockpit, BtnTabScheme };
        foreach (var btn in tabs)
        {
            if (btn == null) continue;
            bool isActive = (btn.Tag as string) == _currentVisualKey;
            btn.Background = isActive ? new SolidColorBrush(Color.FromRgb(30, 56, 37)) : new SolidColorBrush(Color.FromRgb(37, 42, 48));
            btn.BorderBrush = isActive ? new SolidColorBrush(Color.FromRgb(64, 192, 87)) : new SolidColorBrush(Color.FromRgb(68, 76, 84));
            btn.Foreground = isActive ? new SolidColorBrush(Color.FromRgb(64, 192, 87)) : new SolidColorBrush(Color.FromRgb(176, 188, 200));
        }
    }

    private void BtnVisualTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string key)
        {
            SelectInstructionVisual(key);
        }
    }

    public MainWindow()
    {
        InitializeComponent();
        AttachDynamicHandlers();

        Loaded += (s, e) => ResetPanelState();

        PreviewMouseLeftButtonDown += GlobalClickFilter;
    }

    private void GlobalClickFilter(object sender, MouseButtonEventArgs e)
    {
        if (_currentMode == "Free" || _currentMode == "") return;

        if (e.OriginalSource is DependencyObject el)
        {
            // Если открыто модальное окно инструкций, любые клики внутри него (вкладки, скролл, кнопки) полностью разрешены!
            if (InstructionModalOverlay.Visibility == Visibility.Visible)
            {
                if (IsTargetOrChild(el, "InstructionModalOverlay"))
                {
                    return;
                }
                e.Handled = true;
                return;
            }

            var parentBtn = FindParent<Button>(el);
            if (parentBtn != null && (parentBtn.Name == "BtnAbout" || parentBtn.Name == "BtnExit" || parentBtn.Name == "BtnModeSelect" || parentBtn.Content?.ToString() == "СМЕНИТЬ РЕЖИМ" || parentBtn.Content?.ToString() == "ЗАКРЫТЬ КРЫШКУ" || parentBtn.Content?.ToString() == "ВЫПОЛНЕНО / ПРОДОЛЖИТЬ" || parentBtn.Name.StartsWith("BtnTab")))
            {
                return;
            }

            var parentBorder = FindParent<Border>(el);
            if (parentBorder != null && (parentBorder.Name == "MainMenuOverlay" || parentBorder.Name == "TopHud" || parentBorder.Name == "FuseInfoOverlay"))
            {
                return;
            }

            if (_tutorialStepIndex >= _currentTutorial.Count)
            {
                e.Handled = true;
                return;
            }

            string targetName = _currentTutorial[_tutorialStepIndex].TargetControlName;

            // Инструкции не закрываются по случайному клику (переход только по кнопке "ВЫПОЛНЕНО / ПРОДОЛЖИТЬ")
            if (targetName == "Intro" || targetName.StartsWith("Intro"))
            {
                e.Handled = true;
                return;
            }

            if (IsTargetOrChild(el, targetName))
            {
                return;
            }
        }

        e.Handled = true;
    }

    private bool IsTargetOrChild(DependencyObject child, string targetName)
    {
        DependencyObject? current = child;
        while (current != null)
        {
            if (current is FrameworkElement fe)
            {
                if (fe.Name == targetName || fe.Tag?.ToString() == targetName) return true;
                if (fe.Name != null && "Cover" + fe.Name == targetName) return true;
                if (fe.Tag != null && "Cover" + fe.Tag?.ToString() == targetName) return true;
            }

            DependencyObject parent = VisualTreeHelper.GetParent(current);
            if (parent == null && current is FrameworkElement fwElement)
            {
                parent = fwElement.Parent;
            }
            current = parent;
        }
        return false;
    }

    private T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        DependencyObject parentObject = VisualTreeHelper.GetParent(child);
        if (parentObject == null) return null;
        if (parentObject is T parent) return parent;
        return FindParent<T>(parentObject);
    }

    private void AttachDynamicHandlers()
    {
        foreach (UIElement child in MainCanvas.Children)
        {
            if (child is Image img && img.Name != null && img.Name.StartsWith("Lamp"))
            {
                img.Cursor = Cursors.Hand;
                img.MouseLeftButtonDown += Lamp_MouseLeftButtonDown;
            }
        }

        if (FindName("SensorHourMeter") is Image hourMeter)
        {
            hourMeter.Cursor = Cursors.Hand;
            hourMeter.Tag = "HourMeter";
            hourMeter.MouseLeftButtonDown += Sensor_MouseDown;
        }
    }

    private async void Lamp_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Image lamp) return;

        ShowControlInfo(lamp, lamp.Name);

        bool isGreenLamp = true;
        if (lamp.Source != null && lamp.Source.ToString().Contains("red", StringComparison.OrdinalIgnoreCase))
        {
            isGreenLamp = false;
        }

        UpdateLampVisual(lamp, true, isGreenLamp);

        try
        {
            await Task.Delay(2000);
        }
        catch { }

        bool shouldBeOn = false;
        string toggleName = lamp.Name.Replace("LampTop", "Toggle");
        if (FindName(toggleName) is ToggleButton toggle)
        {
            shouldBeOn = toggle.IsChecked == true;
        }

        UpdateLampVisual(lamp, shouldBeOn, isGreenLamp);
    }

    private void BtnModeSelect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string modeTag) return;

        _currentMode = modeTag;
        _tutorialStepIndex = 0;
        _currentTutorial.Clear();
        TargetHighlighter.Visibility = Visibility.Collapsed;

        ResetPanelState();

        switch (modeTag)
        {
            case "Free":
                TxtCurrentMode.Text = "СВОБОДНОЕ ОЗНАКОМЛЕНИЕ";
                TacticalInfoCard.Visibility = Visibility.Collapsed;
                break;
            case "Normal":
                TxtCurrentMode.Text = "ШТАТНЫЙ ПУСК ДВИГАТЕЛЯ";
                LoadNormalStartTutorial();
                ShowCurrentTutorialStep();
                break;
            case "Pump":
                TxtCurrentMode.Text = "ПУСК ДВИГАТЕЛЯ С ПОДКАЧКОЙ";
                LoadPumpStartTutorial();
                ShowCurrentTutorialStep();
                break;
            case "Winter":
                TxtCurrentMode.Text = "ЗИМНИЙ ПУСК С ПОДОГРЕВОМ";
                LoadWinterStartTutorial();
                ShowCurrentTutorialStep();
                break;
        }

        MainMenuOverlay.Visibility = Visibility.Collapsed;
        TopHud.Visibility = Visibility.Visible;
    }

    private void ResetPanelState()
    {
        ToggleButton[] toggles = { ToggleL1, ToggleL2, ToggleL3, ToggleL4, ToggleL5, ToggleL6, ToggleL7, ToggleL8,
                                   ToggleR1, ToggleR2, ToggleR3, ToggleR4, ToggleR5, ToggleR6, ToggleR7, ToggleR8 };
        foreach (var t in toggles)
        {
            t.IsChecked = false;
            string lampName = t.Name.Replace("Toggle", "LampTop");
            if (FindName(lampName) is Image lamp)
            {
                UpdateLampVisual(lamp, false, true);
            }
        }

        TogglePanelLight.IsChecked = true;
        NightDimOverlay.BeginAnimation(UIElement.OpacityProperty, null);
        NightDimOverlay.Opacity = 0;
        FuseInfoOverlay.Visibility = Visibility.Collapsed;

        if (FindName("SensorHourMeterBright") is Image hm) { hm.BeginAnimation(UIElement.OpacityProperty, null); hm.Opacity = 0; }
        if (FindName("SensorAmmeterBright") is Image am) { am.BeginAnimation(UIElement.OpacityProperty, null); am.Opacity = 0; }
        if (FindName("SensorTurnoverBright") is Image to) { to.BeginAnimation(UIElement.OpacityProperty, null); to.Opacity = 0; }
        if (FindName("SensorSpeedometerBright") is Image sm) { sm.BeginAnimation(UIElement.OpacityProperty, null); sm.Opacity = 0; }
        if (FindName("SensorTemperatureBright") is Image tm) { tm.BeginAnimation(UIElement.OpacityProperty, null); tm.Opacity = 0; }
        if (FindName("SensorOilBright") is Image om) { om.BeginAnimation(UIElement.OpacityProperty, null); om.Opacity = 0; }
        if (FindName("SensorLubricantBright") is Image lm) { lm.BeginAnimation(UIElement.OpacityProperty, null); lm.Opacity = 0; }

        _capStates.Clear();
        string[] coverNames = { "CoverBtn1B", "CoverBtn2B", "CoverBtnL1", "CoverBtnL2", "CoverBtnL3", "CoverBtnR3" };
        foreach (var c in coverNames)
        {
            UpdateCapVisual(c, GetCloseImage(c));
        }

        if (NeedleTemperatureLeft.RenderTransform is RotateTransform r1) { r1.BeginAnimation(RotateTransform.AngleProperty, null); r1.Angle = 140; }
        if (NeedleTemperatureRight.RenderTransform is RotateTransform r2) { r2.BeginAnimation(RotateTransform.AngleProperty, null); r2.Angle = -140; }
        if (NeedleAmmeter.RenderTransform is RotateTransform r3) { r3.BeginAnimation(RotateTransform.AngleProperty, null); r3.Angle = -30; }
        if (NeedleTurnover.RenderTransform is RotateTransform r4) { r4.BeginAnimation(RotateTransform.AngleProperty, null); r4.Angle = -165; }
        if (NeedleSpeedometer.RenderTransform is RotateTransform r5) { r5.BeginAnimation(RotateTransform.AngleProperty, null); r5.Angle = -100; }
        if (NeedleOil.RenderTransform is RotateTransform r6) { r6.BeginAnimation(RotateTransform.AngleProperty, null); r6.Angle = -85; }
        if (NeedleLubricant.RenderTransform is RotateTransform r7) { r7.BeginAnimation(RotateTransform.AngleProperty, null); r7.Angle = -85; }
    }

    private void LoadNormalStartTutorial()
    {
        _currentTutorial = new List<TutorialStep>
        {
            new TutorialStep 
            { 
                TargetControlName = "Intro", 
                Title = "ПОДГОТОВКА К ШТАТНОМУ ПУСКУ", 
                Subtitle = "Органы отделения управления (вне щитка)", 
                DefaultVisualKey = "gear",
                Description = "Согласно Руководству по эксплуатации БМП-2 перед пуском двигателя выполните:\n\n" +
                              "1. РЫЧАГ ПЕРЕКЛЮЧЕНИЯ ПЕРЕДАЧ (справа от сиденья водителя) — установить в нейтральное положение (Н).\n" +
                              "2. СТОЯНОЧНЫЙ ТОРМОЗ (рукоятка справа под щитком) — затянуть на себя до фиксации (горит табло 'ОТПУСТИ РУЧНОЙ ТОРМОЗ').\n" +
                              "3. ТОПЛИВНЫЙ КРАН (рукоятка крана питания топливом на перегородке за сиденьем водителя справа) — повернуть в положение 'ОТКРЫТ' (стрелка вниз вдоль магистрали баков).\n" +
                              "4. ВЕНТИЛЬ ВОЗДУШНОГО БАЛЛОНА (слева сзади у сиденья) — плавно отвернуть маховичок до упора, контролируя давление по манометру пневмосистемы (норма 120-150 кгс/см²).\n" +
                              "5. РУКОЯТКА РУЧНОЙ ПОДАЧИ ТОПЛИВА (слева от рулевой колонки) — подать вперед в положение средней подачи.\n" +
                              "6. ПЕДАЛЬ ГЛАВНОГО ФРИКЦИОНА (левая крайняя педаль) — выжать до упора для отключения трансмиссии от коленвала.\n\n" +
                              "Нажмите кнопку ниже для перехода к манипуляциям на приборном щитке."
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR8", 
                Title = "ШАГ 1: ВЫКЛЮЧАТЕЛЬ БАТАРЕЙ", 
                Subtitle = "Подключение бортовой сети", 
                Description = "Переведите тумблер 'БАТАРЕИ' вверх. По амперметру В-1 убедитесь в наличии напряжения и отсутствии короткого замыкания." 
            },
            new TutorialStep 
            { 
                TargetControlName = "CoverBtnL3", 
                Title = "ШАГ 2: ПРОКАЧКА СИСТЕМЫ СМАЗКИ", 
                Subtitle = "Маслозакачивающий насос (МЗН)", 
                Description = "Откиньте защитную предохранительную крышку и нажмите кнопку МЗН. Удерживайте кнопку до создания давления масла по манометру МАСЛО ДВ не менее 2.0-2.5 кгс/см² (не более 15-20 секунд)." 
            },
            new TutorialStep 
            { 
                TargetControlName = "IntroPedalCheck", 
                Title = "ВЫЖИМ СЦЕПЛЕНИЯ ПЕРЕД СТАРТОМ", 
                Subtitle = "Главный фрикцион (педаль)", 
                DefaultVisualKey = "pedals",
                Description = "Непосредственно перед подачей сжатого воздуха и включением стартера:\n\n" +
                              "1. Убедитесь, что педаль главного фрикциона (крайняя левая) полностью выжата ногой до полика машины.\n" +
                              "2. Рычаг КПП находится строго в фиксированном нейтральном положении.\n" +
                              "3. Рукоятка подачи топлива установлена на устойчивую подачу (примерно на 1/3-1/2 хода вперед).\n\n" +
                              "Нажмите кнопку ниже и произведите запуск с щитка."
            },
            new TutorialStep 
            { 
                TargetControlName = "BtnCapR2", 
                Title = "ШАГ 3: ОСНОВНОЙ ПУСК ВОЗДУХОМ", 
                Subtitle = "Пневматический запуск", 
                Description = "Нажмите и удерживайте кнопку пуска сжатым воздухом. Воздухораспределитель подает воздух высокого давления в цилиндры, раскручивая коленвал." 
            },
            new TutorialStep 
            { 
                TargetControlName = "BtnCapR1", 
                Title = "ШАГ 4: КОМБИНИРОВАННЫЙ ПУСК", 
                Subtitle = "Подключение электростартера С5-2С", 
                Description = "Одновременно с воздухом нажмите кнопку включения электростартера. При первых вспышках отпустите кнопки и плавно отпустите педаль фрикциона." 
            }
        };
    }

    private void LoadPumpStartTutorial()
    {
        _currentTutorial = new List<TutorialStep>
        {
            new TutorialStep 
            { 
                TargetControlName = "Intro", 
                Title = "ПОДГОТОВКА К ПУСКУ С ПОДКАЧКОЙ", 
                Subtitle = "Органы отделения управления (вне щитка)", 
                DefaultVisualKey = "fuel",
                Description = "При длительной стоянке или возможном завоздушивании топливной магистрали выполните подготовку:\n\n" +
                              "1. РЫЧАГ ПЕРЕКЛЮЧЕНИЯ ПЕРЕДАЧ (справа) — проверить нейтраль.\n" +
                              "2. СТОЯНОЧНЫЙ ТОРМОЗ (справа) — затянуть на стопор.\n" +
                              "3. РУЧНОЙ ТОПЛИВНЫЙ КРАН (сзади справа на перегородке) — открыть полностью.\n" +
                              "4. ПЕДАЛЬ СЦЕПЛЕНИЯ / ГЛАВНОГО ФРИКЦИОНА (крайняя левая) — выжать до пола.\n" +
                              "5. РУЧНАЯ ПОДАЧА ТОПЛИВА (акселератор) — установить в среднее положение.\n" +
                              "6. ЖАЛЮЗИ СИСТЕМЫ ОХЛАЖДЕНИЯ (рукоятка привода жалюзи справа вверху) — открыть для обеспечения теплоотвода.\n\n" +
                              "Нажмите кнопку ниже для перехода к приборному щитку."
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR8", 
                Title = "ШАГ 1: БОРТОВАЯ ЭЛЕКТРОСЕТЬ", 
                Subtitle = "Включение батарей", 
                Description = "Включите тумблер выключателя батарей вверх, подав питание на шины приборного щитка." 
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleL4", 
                Title = "ШАГ 2: ТОПЛИВОПОДКАЧКА (БЦН)", 
                Subtitle = "Центробежный насос БЦН", 
                Description = "Включите тумблер БЦН (насос бака) на 15-20 секунд для создания избыточного давления в топливном насосе высокого давления (ТНВД) и удаления воздушных пробок." 
            },
            new TutorialStep 
            { 
                TargetControlName = "CoverBtnL3", 
                Title = "ШАГ 3: МАСЛОЗАКАЧИВАЮЩИЙ НАСОС", 
                Subtitle = "Предпусковая смазка", 
                Description = "Откройте крышку МЗН и нажмите кнопку, создав давление масла в магистрали дизеля УТД-20 не менее 2.5 кгс/см²." 
            },
            new TutorialStep 
            { 
                TargetControlName = "IntroPedalPump", 
                Title = "КОНТРОЛЬ СЦЕПЛЕНИЯ И ТРАНСМИССИИ", 
                Subtitle = "Педаль главного фрикциона", 
                DefaultVisualKey = "pedals",
                Description = "Перед включением стартера при пуске с подкачкой:\n\n" +
                              "1. Проверьте, выжата ли до отказа педаль главного фрикциона (левая).\n" +
                              "2. Рычаг переключения передач находится в нейтрали.\n" +
                              "3. Рукоятка ручного привода подачи топлива слегка подана вперед.\n\n" +
                              "Нажмите кнопку ниже для выполнения пуска."
            },
            new TutorialStep 
            { 
                TargetControlName = "BtnCapR1", 
                Title = "ШАГ 4: ДУБЛИРУЮЩИЙ ПУСК СТАРТЕРОМ", 
                Subtitle = "Пуск мощным стартером", 
                Description = "Нажмите пусковую кнопку стартера. После устойчивой раскрутки коленвала двигатель выходит на обороты." 
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleL4", 
                Title = "ШАГ 5: ВЫКЛЮЧЕНИЕ БЦН", 
                Subtitle = "Перевод на штатный насос двигателя", 
                Description = "После выхода двигателя на устойчивые обороты выключите подкачивающий насос БЦН тумблером вниз (далее подачу топлива осуществляет штатная помпа ТНВД)." 
            }
        };
    }

    private void LoadWinterStartTutorial()
    {
        _currentTutorial = new List<TutorialStep>
        {
            new TutorialStep 
            { 
                TargetControlName = "Intro", 
                Title = "ПОДГОТОВКА К ПУСКУ ПРИ НИЗКИХ ТЕМПЕРАТУРАХ", 
                Subtitle = "Проверка систем силовой установки (вне щитка)", 
                DefaultVisualKey = "fuel",
                Description = "При температуре окружающего воздуха ниже +5°C пуск холодного дизеля без подогрева ЗАПРЕЩЕН!\n\n" +
                              "1. РЫЧАГ КОРОБКИ ПЕРЕДАЧ (справа) — перевести в нейтраль (Н).\n" +
                              "2. СТОЯНОЧНЫЙ ТОРМОЗ (справа) — зафиксировать.\n" +
                              "3. КРАН ТОПЛИВНЫЙ ПОДОГРЕВАТЕЛЯ (на перегородке силового отделения справа внизу) — открыть кран подачи топлива к котлу подогревателя.\n" +
                              "4. КРАН СИСТЕМЫ ПИТАНИЯ ДВИГАТЕЛЯ — открыть полностью.\n" +
                              "5. ПЕДАЛЬ ГЛАВНОГО ФРИКЦИОНА — зафиксировать выжатой.\n" +
                              "6. ВЕНТИЛЬ БАЛЛОНА СЖАТОГО ВОЗДУХА — открыть полностью (для последующего пневмопуска).\n\n" +
                              "Нажмите кнопку ниже для включения цепей котла-подогревателя."
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR8", 
                Title = "ШАГ 1: ПИТАНИЕ СЕТИ", 
                Subtitle = "Включение батарей", 
                Description = "Включите выключатель батарей для подачи тока на запальную свечу и электронасос подогревателя." 
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR5", 
                Title = "ШАГ 2: НАКАЛ СВЕЧИ ПОДОГРЕВАТЕЛЯ", 
                Subtitle = "Запальная свеча", 
                Description = "Включите тумблер свечи вверх и выдержите 30-40 секунд для разогрева спирали накаливания в камере котла." 
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR6", 
                Title = "ШАГ 3: ЗАПУСК КОТЛА-ПОДОГРЕВАТЕЛЯ", 
                Subtitle = "Обогрев двигателя", 
                Description = "Включите тумблер насосного узла подогревателя. Топливо воспламеняется, начинается циркуляция горячей жидкости и прогрев картера." 
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR5", 
                Title = "ШАГ 4: ВЫКЛЮЧЕНИЕ СВЕЧИ", 
                Subtitle = "Прекращение накала", 
                Description = "После уверенного гула факела горения в котле выключите свечу зажигания, чтобы не разряжать батареи." 
            },
            new TutorialStep 
            { 
                TargetControlName = "ToggleR6", 
                Title = "ШАГ 5: ОТКЛЮЧЕНИЕ ПОДОГРЕВАТЕЛЯ", 
                Subtitle = "Двигатель разогрет до нормы", 
                Description = "После прогрева охлаждающей жидкости до +30..+40°C выключите насосный узел подогревателя." 
            },
            new TutorialStep 
            { 
                TargetControlName = "IntroGearCheck", 
                Title = "ПРОВЕРКА ТРАНСМИССИИ ПЕРЕД ПРОКРУТКОЙ", 
                Subtitle = "Действия рычагами и педалями (вне щитка)", 
                DefaultVisualKey = "gear",
                Description = "Перед непосредственным пуском коленвала промерзшей машины:\n\n" +
                              "1. Убедитесь, что педаль главного фрикциона выжата до конца (холодное масло в КПП создает сильное сопротивление).\n" +
                              "2. Проверьте легкость перемещения рычага КПП в нейтрали.\n" +
                              "3. Рукоятку ручной подачи топлива установите в положение максимальной подачи.\n\n" +
                              "Нажмите кнопку ниже для прокачки масла и пуска."
            },
            new TutorialStep 
            { 
                TargetControlName = "CoverBtnL3", 
                Title = "ШАГ 6: ПРОКАЧКА ГОРЯЧЕГО МАСЛА", 
                Subtitle = "Маслозакачивающий насос", 
                Description = "Откройте крышку МЗН и нажмите кнопку для заполнения всех подшипников коленчатого вала маслом." 
            },
            new TutorialStep 
            { 
                TargetControlName = "BtnCapR2", 
                Title = "ШАГ 7: ПНЕВМОПУСК ВОЗДУХОМ", 
                Subtitle = "Срыв коленчатого вала сжатым воздухом", 
                Description = "Нажмите пуск воздухом. Сжатый воздух стронет холодный двигатель с места." 
            },
            new TutorialStep 
            { 
                TargetControlName = "BtnCapR1", 
                Title = "ШАГ 8: КОМБИНИРОВАННЫЙ ЗАПУСК", 
                Subtitle = "Стартер + воздух", 
                Description = "Нажмите кнопку стартера одновременно с воздухом. Двигатель уверенно запускается и выходит на устойчивые обороты." 
            }
        };
    }

    private void ShowCurrentTutorialStep()
    {
        if (_tutorialStepIndex >= _currentTutorial.Count)
        {
            InstructionModalOverlay.Visibility = Visibility.Collapsed;
            TacticalInfoCard.SetInfo("СЦЕНАРИЙ ЗАВЕРШЕН", "Двигатель успешно запущен", "Выполнены все действия согласно инструкции по эксплуатации БМП-2.");
            TacticalInfoCard.Visibility = Visibility.Visible;
            Canvas.SetLeft(TacticalInfoCard, 1920 / 2.0 - 220);
            Canvas.SetTop(TacticalInfoCard, 100);
            TargetHighlighter.Visibility = Visibility.Collapsed;
            
            StartEngineAnimation();
            return;
        }

        var step = _currentTutorial[_tutorialStepIndex];

        // Если это модальная вводная или промежуточная инструкция (рычаги, педали, краны)
        if (step.TargetControlName == "Intro" || step.TargetControlName.StartsWith("Intro"))
        {
            TargetHighlighter.Visibility = Visibility.Collapsed;
            TacticalInfoCard.Visibility = Visibility.Collapsed;

            TxtInstructionTitle.Text = step.Title;
            TxtInstructionSubtitle.Text = step.Subtitle;
            TxtInstructionContent.Text = step.Description;
            SelectInstructionVisual(step.DefaultVisualKey);
            InstructionModalOverlay.Visibility = Visibility.Visible;
            return;
        }

        InstructionModalOverlay.Visibility = Visibility.Collapsed;
        TacticalInfoCard.SetInfo(step.Title, step.Subtitle, step.Description);

        FrameworkElement? targetEl = FindName(step.TargetControlName) as FrameworkElement 
                                     ?? FindName("Cover" + step.TargetControlName.Replace("Cover", "")) as FrameworkElement;

        if (targetEl != null)
        {
            PositionInfoCardNear(targetEl);
            PositionHighlighter(targetEl);
        }

        TacticalInfoCard.Visibility = Visibility.Visible;
    }

    private void BtnContinueInstruction_Click(object sender, RoutedEventArgs e)
    {
        InstructionModalOverlay.Visibility = Visibility.Collapsed;
        _tutorialStepIndex++;
        ShowCurrentTutorialStep();
    }

    private void StartEngineAnimation()
    {
        // 1. Стандартные сенсоры (масло, смазка КПП, амперметр) работают в штатном режиме запуска
        AnimateNeedleRunning(NeedleOil, -35, 10, 1.0);       
        AnimateNeedleRunning(NeedleLubricant, -40, 5, 1.0);  
        AnimateNeedleRunning(NeedleAmmeter, -20, 15, 0.8);   

        // 2. Температура охлаждающей жидкости и масла плавно повышается в течение 30 секунд.
        // Обе стрелки в целом пониже, при этом левая стрелка ниже, чем правая стрелка:
        // Левая шкала (охлаждающая жидкость): от 85° поднимается до 58°
        AnimateNeedleSmooth(NeedleTemperatureLeft, 85, 58, TimeSpan.FromSeconds(30), 0.5);
        // Правая шкала (масло): от -70° поднимается до -42° (выше левой стрелки)
        AnimateNeedleSmooth(NeedleTemperatureRight, -70, -42, TimeSpan.FromSeconds(30), 0.5);

        // 3. Тахометр и спидометр:
        // Тахометр набирает до 15 (~ -40°), затем сбрасывает обороты чуть ниже (до ~ -85°).
        // Как только обороты полностью сброшены (дошли до нижнего этапа), начинает плавно подниматься стрелка спидометра!
        AnimateNeedleTurnoverAndSpeedometer(NeedleTurnover, -60, -40, -85, NeedleSpeedometer, -100, -55);
    }

    private void AnimateNeedleSmooth(Image needle, double fromAngle, double toAngle, TimeSpan duration, double jitterAmp)
    {
        if (needle.RenderTransform is not RotateTransform rotate) return;

        DoubleAnimation smoothAnim = new DoubleAnimation
        {
            From = fromAngle,
            To = toAngle,
            Duration = duration,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        smoothAnim.Completed += (s, e) =>
        {
            if (_currentMode != "" && _currentMode != "Free")
            {
                DoubleAnimation jitter = new DoubleAnimation
                {
                    From = toAngle - jitterAmp,
                    To = toAngle + jitterAmp,
                    Duration = TimeSpan.FromMilliseconds(80),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                rotate.BeginAnimation(RotateTransform.AngleProperty, jitter);
            }
        };

        rotate.BeginAnimation(RotateTransform.AngleProperty, smoothAnim);
    }

    private void AnimateNeedleTurnoverAndSpeedometer(Image turnoverNeedle, double startAngle, double peakAngle, double idleAngle, Image speedoNeedle, double speedoStartAngle, double speedoTargetAngle)
    {
        if (turnoverNeedle.RenderTransform is not RotateTransform turnoverRotate) return;

        // Фаза 1: набор оборотов до 15 (~3.5 сек)
        double riseSec = 3.5;
        // Фаза 2: сброс оборотов до холостого хода (~12 сек)
        double dropSec = 12.0;

        DoubleAnimation riseAnim = new DoubleAnimation
        {
            From = startAngle,
            To = peakAngle,
            Duration = TimeSpan.FromSeconds(riseSec),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        riseAnim.Completed += (s, e) =>
        {
            if (_currentMode == "" || _currentMode == "Free") return;

            // Фаза 2: плавное опускание оборотов до холостого хода
            DoubleAnimation dropAnim = new DoubleAnimation
            {
                From = peakAngle,
                To = idleAngle,
                Duration = TimeSpan.FromSeconds(dropSec),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            dropAnim.Completed += (s2, e2) =>
            {
                if (_currentMode != "" && _currentMode != "Free")
                {
                    // Дрожание стрелки тахометра на холостом ходу
                    DoubleAnimation jitter = new DoubleAnimation
                    {
                        From = idleAngle - 1.2,
                        To = idleAngle + 1.2,
                        Duration = TimeSpan.FromMilliseconds(70),
                        AutoReverse = true,
                        RepeatBehavior = RepeatBehavior.Forever
                    };
                    turnoverRotate.BeginAnimation(RotateTransform.AngleProperty, jitter);

                    // Стрелка спидометра начинает подниматься ТОЛЬКО ПОСЛЕ ТОГО, как обороты полностью упали!
                    StartSpeedometerRise(speedoNeedle, speedoStartAngle, speedoTargetAngle, TimeSpan.FromSeconds(14.0));
                }
            };

            turnoverRotate.BeginAnimation(RotateTransform.AngleProperty, dropAnim);
        };

        turnoverRotate.BeginAnimation(RotateTransform.AngleProperty, riseAnim);
    }

    private void StartSpeedometerRise(Image speedoNeedle, double fromAngle, double toAngle, TimeSpan duration)
    {
        if (speedoNeedle.RenderTransform is not RotateTransform rotate) return;

        DoubleAnimation speedAnim = new DoubleAnimation
        {
            From = fromAngle,
            To = toAngle,
            Duration = duration,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        speedAnim.Completed += (s, e) =>
        {
            if (_currentMode != "" && _currentMode != "Free")
            {
                DoubleAnimation jitter = new DoubleAnimation
                {
                    From = toAngle - 0.4,
                    To = toAngle + 0.4,
                    Duration = TimeSpan.FromMilliseconds(90),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                rotate.BeginAnimation(RotateTransform.AngleProperty, jitter);
            }
        };

        rotate.BeginAnimation(RotateTransform.AngleProperty, speedAnim);
    }

    private void AnimateNeedleRunning(Image needle, double fromAngle, double toAngle, double jitterAmp)
    {
        if (needle.RenderTransform is not RotateTransform rotate) return;

        DoubleAnimation startupAnim = new DoubleAnimation
        {
            From = fromAngle,
            To = toAngle,
            Duration = TimeSpan.FromMilliseconds(2000),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        startupAnim.Completed += (s, e) =>
        {
            if (_currentMode != "" && _currentMode != "Free")
            {
                DoubleAnimation jitter = new DoubleAnimation
                {
                    From = toAngle - jitterAmp,
                    To = toAngle + jitterAmp,
                    Duration = TimeSpan.FromMilliseconds(70),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                rotate.BeginAnimation(RotateTransform.AngleProperty, jitter);
            }
        };

        rotate.BeginAnimation(RotateTransform.AngleProperty, startupAnim);
    }

    private void PositionHighlighter(FrameworkElement target)
    {
        Point pos = target.TranslatePoint(new Point(0, 0), MainCanvas);
        
        double width = target.ActualWidth > 0 ? target.ActualWidth : (double.IsNaN(target.Width) ? 60 : target.Width);
        double height = target.ActualHeight > 0 ? target.ActualHeight : (double.IsNaN(target.Height) ? 60 : target.Height);

        TargetHighlighter.Width = width + 12;
        TargetHighlighter.Height = height + 12;
        Canvas.SetLeft(TargetHighlighter, pos.X - 6);
        Canvas.SetTop(TargetHighlighter, pos.Y - 6);
        
        TargetHighlighter.Visibility = Visibility.Visible;
    }

    private void AdvanceTutorial(string actionedControlName)
    {
        if (_currentMode == "Free" || _tutorialStepIndex >= _currentTutorial.Count) return;

        if (_currentTutorial[_tutorialStepIndex].TargetControlName == actionedControlName ||
            ("Cover" + actionedControlName) == _currentTutorial[_tutorialStepIndex].TargetControlName ||
            actionedControlName.Replace("Cover", "") == _currentTutorial[_tutorialStepIndex].TargetControlName)
        {
            _tutorialStepIndex++;
            ShowCurrentTutorialStep();
        }
    }

    private void BtnShowMenu_Click(object sender, RoutedEventArgs e)
    {
        _currentMode = "";
        TargetHighlighter.Visibility = Visibility.Collapsed;
        MainMenuOverlay.Visibility = Visibility.Visible;
        TopHud.Visibility = Visibility.Collapsed;
        TacticalInfoCard.Visibility = Visibility.Collapsed;
    }

    private static DropShadowEffect CreateLampGlow(Color color)
    {
        return new DropShadowEffect
        {
            Color = color,
            BlurRadius = 35,
            ShadowDepth = 0,
            Opacity = 1.0
        };
    }

    private void UpdateLampVisual(Image lamp, bool isLit, bool isGreen)
    {
        if (isGreen)
        {
            lamp.Source = isLit ? _imgGreenBright : _imgGreenOff;
            lamp.Effect = isLit ? CreateLampGlow(Color.FromRgb(40, 255, 80)) : null;
        }
        else
        {
            lamp.Source = isLit ? _imgRedBright : _imgRedOff;
            lamp.Effect = isLit ? CreateLampGlow(Color.FromRgb(255, 45, 25)) : null;
        }

        Panel.SetZIndex(lamp, isLit ? 50 : 0);
    }

    private void ShowControlInfo(FrameworkElement? targetElement, string tagOrName)
    {
        if (_currentMode != "Free") return;

        var (title, subtitle, desc) = GetControlInfoText(tagOrName);
        TacticalInfoCard.SetInfo(title, subtitle, desc);

        if (targetElement != null)
        {
            PositionInfoCardNear(targetElement);
        }

        TacticalInfoCard.Visibility = Visibility.Visible;
    }

    private void PositionInfoCardNear(FrameworkElement target)
    {
        Point pos = target.TranslatePoint(new Point(0, 0), MainCanvas);

        double targetWidth = target.ActualWidth > 0 ? target.ActualWidth : (double.IsNaN(target.Width) ? 60 : target.Width);
        double targetHeight = target.ActualHeight > 0 ? target.ActualHeight : (double.IsNaN(target.Height) ? 60 : target.Height);

        const double cardWidth = 520;
        const double cardHeight = 240;
        const double spacing = 20;

        double cardX;
        if ((pos.X + targetWidth + spacing + cardWidth) <= 1900)
        {
            cardX = pos.X + targetWidth + spacing;
        }
        else if ((pos.X - spacing - cardWidth) >= 20)
        {
            cardX = pos.X - spacing - cardWidth;
        }
        else
        {
            double spaceRight = 1920 - (pos.X + targetWidth);
            double spaceLeft = pos.X;
            cardX = spaceRight >= spaceLeft ? (pos.X + targetWidth + spacing) : (pos.X - cardWidth - spacing);
        }

        cardX = Math.Clamp(cardX, 20, 1920 - cardWidth - 20);

        double cardY = pos.Y + (targetHeight / 2.0) - (cardHeight / 2.0);
        cardY = Math.Clamp(cardY, 30, 1080 - cardHeight - 30);

        Canvas.SetLeft(TacticalInfoCard, cardX);
        Canvas.SetTop(TacticalInfoCard, cardY);
    }

    private void ToggleSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle) return;

        if (_currentMode == "Free")
        {
            ShowControlInfo(toggle, toggle.Name);
        }
        else
        {
            AdvanceTutorial(toggle.Name);
        }

        if (toggle.Name == "TogglePanelLight")
        {
            bool isNight = toggle.IsChecked == false;

            var dimAnim = new DoubleAnimation
            {
                To = isNight ? 0.82 : 0.0,
                Duration = TimeSpan.FromMilliseconds(300)
            };
            NightDimOverlay.BeginAnimation(UIElement.OpacityProperty, dimAnim);

            var dialAnim = new DoubleAnimation
            {
                To = isNight ? 1.0 : 0.0,
                Duration = TimeSpan.FromMilliseconds(300)
            };

            if (FindName("SensorHourMeterBright") is Image hm) hm.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            if (FindName("SensorAmmeterBright") is Image am) am.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            if (FindName("SensorTurnoverBright") is Image to) to.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            if (FindName("SensorSpeedometerBright") is Image sm) sm.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            if (FindName("SensorTemperatureBright") is Image tm) tm.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            if (FindName("SensorOilBright") is Image om) om.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            if (FindName("SensorLubricantBright") is Image lm) lm.BeginAnimation(UIElement.OpacityProperty, dialAnim);
            return;
        }

        string lampName = toggle.Name.Replace("Toggle", "LampTop");
        if (FindName(lampName) is Image lamp)
        {
            UpdateLampVisual(lamp, toggle.IsChecked == true, isGreen: true);
        }
    }

    private void PushButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;

        if (_currentMode == "Free")
        {
            ShowControlInfo(btn, btn.Name);
        }
        else
        {
            AdvanceTutorial(btn.Name);
        }
    }

    private BitmapImage GetCloseImage(string btnName)
    {
        return btnName switch
        {
            "CoverBtn1B" => _imgCapClose1B,
            "CoverBtn2B" => _imgCapClose2B,
            _ => _imgCapClose
        };
    }

    private void CapArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string btnName) return;

        bool isOpen = _capStates.GetValueOrDefault(btnName, false);
        isOpen = !isOpen;
        _capStates[btnName] = isOpen;

        UpdateCapVisual(btnName, isOpen ? _imgCapOpen : GetCloseImage(btnName));
    }

    private void ButtonArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string btnName) return;

        bool isOpen = _capStates.GetValueOrDefault(btnName, false);
        if (!isOpen)
        {
            _capStates[btnName] = true;
            UpdateCapVisual(btnName, _imgCapOpen);
            return; 
        }

        if (_currentMode == "Free")
        {
            ShowControlInfo(el, btnName);
        }
        else
        {
            AdvanceTutorial(btnName);
        }

        el.CaptureMouse();
        UpdateCapVisual(btnName, _imgCapPressed);
    }

    private void ButtonArea_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string btnName) return;

        if (el.IsMouseCaptured)
        {
            el.ReleaseMouseCapture();
        }

        bool isOpen = _capStates.GetValueOrDefault(btnName, false);
        if (isOpen)
        {
            UpdateCapVisual(btnName, _imgCapOpen);
        }
    }

    private void ButtonArea_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string btnName) return;

        if (el.IsMouseCaptured)
        {
            el.ReleaseMouseCapture();
        }

        bool isOpen = _capStates.GetValueOrDefault(btnName, false);
        if (isOpen)
        {
            UpdateCapVisual(btnName, _imgCapOpen);
        }
    }

    private void UpdateCapVisual(string btnName, BitmapImage image)
    {
        if (FindName("Img" + btnName) is Image img1)
        {
            img1.Source = image;
        }
        else if (FindName("Img_" + btnName) is Image img2)
        {
            img2.Source = image;
        }
    }

    private void Sensor_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;

        if (_currentMode == "Free")
        {
            ShowControlInfo(el, tag);
            var rand = new Random();
            AnimateNeedlesRecursively(el, rand);
        }
    }

    private void AnimateNeedlesRecursively(DependencyObject parent, Random rand)
    {
        if (parent is not Panel panel) return;

        foreach (UIElement child in panel.Children)
        {
            if (child is Image { Name: not null } img && img.Name.StartsWith("Needle") && img.RenderTransform is RotateTransform rotate)
            {
                double baseAngle = img.Name switch
                {
                    "NeedleTemperatureLeft" => 70,
                    "NeedleTemperatureRight" => -70,
                    "NeedleAmmeter" => -20,
                    "NeedleTurnover" => -60,
                    "NeedleSpeedometer" => -100,
                    "NeedleOil" => -35,
                    "NeedleLubricant" => -40,
                    _ => 0
                };

                double targetAngle = img.Name switch
                {
                    "NeedleTemperatureLeft" => rand.Next(80, 125),
                    "NeedleTemperatureRight" => rand.Next(-125, -80),
                    "NeedleAmmeter" => rand.Next(10, 30),
                    "NeedleTurnover" => rand.Next(-20, 20),
                    "NeedleSpeedometer" => rand.Next(-45, 90),
                    "NeedleOil" => rand.Next(0, 25),
                    "NeedleLubricant" => rand.Next(0, 25),
                    _ => rand.Next(-60, 60)
                };

                var anim = new DoubleAnimation
                {
                    From = baseAngle,
                    To = targetAngle,
                    Duration = TimeSpan.FromMilliseconds(1000),
                    AutoReverse = true,
                    EasingFunction = new ElasticEase { Oscillations = 1, Springiness = 5, EasingMode = EasingMode.EaseOut }
                };
                rotate.BeginAnimation(RotateTransform.AngleProperty, anim);
            }
            else
            {
                AnimateNeedlesRecursively(child, rand);
            }
        }
    }

    private static (string Title, string Subtitle, string Description) GetControlInfoText(string id)
    {
        return id switch
        {
            "Ammeter" => ("АМПЕРМЕТР В-1", "Контроль тока", "Показывает силу зарядного (в плюсовой зоне) или разрядного (в минусовой зоне) тока аккумуляторных батарей. При работающем двигателе стрелка должна быть в плюсовой зоне."),
            "HourMeter" => ("СЧЕТЧИК МОТОЧАСОВ", "Учёт времени", "Регистрирует суммарное время работы силовой установки (дизеля УТД-20С1) в часах."),
            "Turnover" => ("ТАХОМЕТР ТЭ-48", "Обороты двигателя", "Указывает частоту вращения коленчатого вала в сотнях об/мин. Максимальные рабочие обороты двигателя БМП-2 — 2600 об/мин."),
            "Speedometer" => ("СПИДОМЕТР", "Скорость и пробег", "Отображает текущую скорость движения машины (км/ч) и пройденный километраж. Максимальная скорость по шоссе — 65 км/ч."),
            "Temperature" => ("ТЕРМОМЕТР ТУЭ-48", "Контроль температуры", "Двойной указатель: отображает температуру охлаждающей жидкости (слева) и масла двигателя (справа)."),
            "Oil" => ("МАСЛО ДВ.", "Давление масла двигателя", "Показывает давление в системе смазки дизеля. Нормальное эксплуатационное значение — 4-5 кгс/см²."),
            "Lubricant" => ("СМАЗКА КПП", "Давление смазки", "Отображает теку давление масла в системе смазки силовой передачи (коробки передач)."),

            // --- Левая группа тумблеров (ToggleL1 - ToggleL8) ---
            "ToggleL1" => ("ТДА", "Термодымовая аппаратура", "Включение насоса ТДА многократного действия для впрыска дизельного топлива в выпускной коллектор и постановки маскирующей дымовой завесы."),
            "ToggleL2" => ("ФАРА ТВНЕ", "Ночное видение", "Включение фары (ФГ-125) инфракрасного или белого света при вождении с прибором ночного видения ТВНЕ-1ПА."),
            "ToggleL3" => ("ГПК", "Гирополукомпас", "Включение гирополукомпаса ГПК-59 для выдерживания заданного направления движения машины по азимуту."),
            "ToggleL4" => ("БЦН", "Топливный насос", "Включение топливного центробежного насоса (БЦН) бака для предпусковой прокачки топливной системы и удаления воздушных пробок."),
            "ToggleL5" => ("ОХЛАЖД. ДВИГАТ.", "Система охлаждения", "Управление режимом охлаждения дизеля (включение принудительного охлаждения и открытие створок жалюзи)."),
            "ToggleL6" => ("ОТКАЧКА НОС", "Водооткачивающий насос", "Включение носового водооткачивающего насоса силовой передачи для откачки поступающей забортной воды при преодолении водных преград на плаву."),
            "ToggleL7" => ("ОТКАЧКА КОРМА", "Водооткачивающий насос", "Включение кормового водооткачивающего насоса десантного отделения машины."),
            "ToggleL8" => ("ПАЗ", "Противоатомная защита", "Включение системы коллективной защиты от оружия массового поражения (герметизация обитаемых отделений и фильтровентиляция ФВУ)."),

            // --- Правая группа тумблеров (ToggleR1 - ToggleR8) ---
            "ToggleR1" => ("ФАРА ОНВ", "Ночное освещение", "Включение фары освещения при вождении с очками ночного видения (ОНВ) или прибором ночного видения механика-водителя."),
            "ToggleR2" => ("ФАРА ТФ", "Танковая фара", "Включение фары со светомаскировочной насадкой (ФГ-127) для скрытного ночного движения машины."),
            "ToggleR3" => ("НАГНЕТАТЕЛЬ", "Система ФВУ", "Включение нагнетателя-сепаратора фильтровентиляционной установки (ФВУ) для создания избыточного давления очищенного воздуха в обитаемых отделениях корпуса."),
            "ToggleR4" => ("ГАБАРИТ К.Д.С.", "Дорожная сигнализация", "Включение передних и кормовых габаритных огней, а также пульта коробки дорожной сигнализации (КДС)."),
            "ToggleR5" => ("СВЕЧА ПОДОГРЕВАТЕЛЯ", "Система пуска", "Включение запальной свечи накаливания в котле форсуночного подогревателя при зимнем разогреве силовой установки."),
            "ToggleR6" => ("ОБОГРЕВ ДВИГАТ.", "Подогреватель", "Включение электродвигателя насосного узла котла-подогревателя (прокачка подогретой охлаждающей жидкости и масла)."),
            "ToggleR7" => ("ПЛАВ", "Водоотражательный щиток", "Управление пневмоцилиндром подъема переднего водоотражательного щитка при входе машины в воду."),
            "ToggleR8" => ("ВЫКЛ. БАТАР.", "Выключатель батарей", "Подключение стартерных аккумуляторных батарей (6СТЭН-140М) к бортовой сети машины."),

            "CoverBtnL1" => ("КЛАПАН ПАЗ", "Герметизация корпуса", "Ручное или аварийное управление клапанами системы противоатомной защиты (ПАЗ) для герметизации обитаемых отделений."),
            "CoverBtnL2" => ("РИОВ (ПРХР)", "Химическая разведка", "Включение прибора радиационной и химической разведки (ПРХР). Выдает команды на автоматическое срабатывание системы ПАЗ."),
            "CoverBtnL3" => ("НАСОС (МЗН)", "Маслозакачивающий насос", "Включение электромотора маслозакачивающего насоса (МЗН) для создания начального давления масла перед пуском дизеля."),

            "CoverBtn1B" => ("ППО - БАЛЛОН 1", "Пожарное оборудование", "Ручной пуск первого баллона автоматической системы ППО с огнегасящим составом (Хладон 114В2) при пожаре."),
            "CoverBtn2B" => ("ППО - БАЛЛОН 2", "Пожарное оборудование", "Ручной пуск второго (резервного) баллона автоматической системы противопожарного оборудования."),

            "BtnRed" => ("ВЫКЛ. ОХЛ. ДВИГАТ.", "Аварийное отключение", "Принудительное отключение вентилятора системы охлаждения (закрытие жалюзи) перед входом машины в воду."),
            "BtnCapR1" => ("СТАРТЕР", "Пуск двигателя", "Включение электростартера (С5-2С мощностью 11 кВт) для прокрутки коленчатого вала при основном пуске двигателя."),
            "BtnCapR2" => ("ПУСК ВОЗДУХОМ", "Пневмопуск", "Подача сжатого воздуха высокого давления из баллонов в цилиндры двигателя для его пневматического (дублирующего) запуска."),
            "CoverBtnR3" => ("УПРАВЛЕНИЕ ЖАЛЮЗИ", "Система охлаждения", "Ручное управление створками жалюзи и эжектором для регулировки температурного режима силовой установки."),

            "TogglePanelLight" => ("ОСВЕЩЕНИЕ ЩИТКА", "Тумблер светомаскировки", "Включает ночную подсветку шкал контрольно-измерительных приборов и затемняет общую панель."),
            "BtnDust" => ("КЛАПАН ОТСОСА ПЫЛИ", "Воздухоочиститель", "Управление электропневматическим клапаном эжекционного автоматического отсоса пыли из бескассетного воздухоочистителя."),
            "BtnMidR" => ("ПНЕВМООБОРУДОВАНИЕ", "Управление клапанами", "Управление воздушными магистралями и автоматом давления (АДУ-2С) бортовой пневмосистемы."),
            "Knob" => ("АЗС", "Автомат защиты сети", "Автомат защиты сети (предохранитель на 5А или 10А) для предотвращения коротких замыканий и перегрузок в электроцепях машины."),

            var s when s.StartsWith("LampTopL") && s.Length > 8 => ("СИГНАЛЬНАЯ ЛАМПА", "Индикация включения", "Подтверждает подачу питания на соответствующую систему левого борта (ТДА, ГПК, БЦН, ПАЗ и др.)."),
            var s when s.StartsWith("LampTopR") && s.Length > 8 => ("СИГНАЛЬНАЯ ЛАМПА", "Индикация включения", "Подтверждает подачу питания на соответствующую систему правого борта (фары ОНВ/ТФ, нагнетатель, габарит КДС, батареи и др.)."),

            // --- Контрольные и аварийные лампы ---
            "LampTopL" => ("ВЫХОД ЗА ГАБАРИТ", "Аварийная сигнализация", "Красная сигнальная лампа. Загорается при выходе ствола пушки или вооружения за безопасные габариты левого борта машины."),
            "LampTopR" => ("ВЫХОД ЗА ГАБАРИТ", "Аварийная сигнализация", "Красная сигнальная лампа. Загорается при выходе ствола пушки или вооружения за безопасные габариты правого борта машины."),
            "LampCenterLeftRed" => ("ПОЖАР", "Система ППО", "Красная лампа. Загорается при возникновении пожара в силовом отделении, выдавая сигнал на применение ППО."),
            "LampCenterRightGreen" => ("ППО ГОТОВ", "Контроль цепей ППО", "Зеленая лампа. Сигнализирует о целостности электрических цепей и готовности противопожарного оборудования."),
            "LampLeftDoorRed" => ("ДВЕРЬ ОТКРЫТА", "Контроль люков", "Загорается при неплотно закрытой левой или правой кормовой двери десантного отделения машины."),
            "LampValveFvu" => ("КЛАПАН ФПТ", "Система ПАЗ", "Сигнализирует об открытом положении клапана фильтра-поглотителя ФПТ-200М системы противоатомной защиты."),

            _ => ("ЭЛЕМЕНТ УПРАВЛЕНИЯ", "Оборудование БМП-2", "Интерактивный элемент щитка механика-водителя.")
        };
    }

    private void Knob_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement el) return;
        ShowControlInfo(el, "Knob");

        _activeKnob = el;
        _lastKnobMousePos = e.GetPosition(this);
        _accumulatedRotation = 0; // Сбрасываем счетчик при новом клике
        el.CaptureMouse();
    }

    private void Knob_MouseMove(object sender, MouseEventArgs e)
    {
        if (_activeKnob == null) return;

        Point currentPos = e.GetPosition(this);
        double deltaX = currentPos.X - _lastKnobMousePos.X;

        if (_activeKnob.RenderTransform is RotateTransform rotate)
        {
            double angleDelta = deltaX * 1.5;
            rotate.Angle = (rotate.Angle + angleDelta) % 360;
            _accumulatedRotation += Math.Abs(angleDelta); // Считаем общий угол поворота

            // Если прокрутили крышку суммарно на 300 условных градусов (открутили)
            if (_accumulatedRotation > 300)
            {
                if (_activeKnob.IsMouseCaptured)
                {
                    _activeKnob.ReleaseMouseCapture();
                }
                
                _activeKnob = null;
                _accumulatedRotation = 0;
                
                // Показываем окно с предохранителем
                FuseInfoOverlay.Visibility = Visibility.Visible;
                return;
            }
        }

        _lastKnobMousePos = currentPos;
    }

    private void Knob_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_activeKnob == null) return;

        if (_activeKnob.IsMouseCaptured)
        {
            _activeKnob.ReleaseMouseCapture();
        }

        _activeKnob = null;
    }

    // Обработчик кнопки закрытия окна предохранителя
    private void BtnCloseFuse_Click(object sender, RoutedEventArgs e)
    {
        FuseInfoOverlay.Visibility = Visibility.Collapsed;
    }

    private void BtnAbout_Click(object sender, RoutedEventArgs e)
    {
        var aboutWindow = new AboutWindow
        {
            Owner = this
        };
        aboutWindow.ShowDialog();
    }

    private void BtnExit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}