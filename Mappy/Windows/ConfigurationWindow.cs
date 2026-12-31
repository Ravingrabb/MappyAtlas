using System;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using KamiLib.Classes;
using KamiLib.CommandManager;
using KamiLib.Extensions;
using KamiLib.Window;
using Mappy.Classes;
using Mappy.Data;
using static Mappy.Windows.SettingsText;

namespace Mappy.Windows;

internal static class SettingsText
{
    internal static string T(string english, string russian) => System.SystemConfig.RussianSettings ? russian : english;

    internal static void Hint(string english, string russian)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 32);
        ImGui.TextUnformatted(T(english, russian));
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    internal static void FadeHint() => Hint("Apply fade opacity under this condition.",
        "Применяет выбранную непрозрачность окна при этом условии.");

    internal static string Option(string name) => T(name, name switch {
        "Disabled" => "Выкл.",
        "Player" => "Игрок",
        "Map" => "Карта",
        "Always" => "Всегда",
        "When Moving" => "В движении",
        "When Focused" => "В фокусе",
        "When Unfocused" => "Без фокуса",
        _ => name,
    });

    internal static bool SettingColor(string label, ref Vector4 color, Vector4 initial)
    {
        ImGui.BeginGroup();
        var changed = ImGui.ColorEdit4($"##{label}", ref color, ImGuiColorEditFlags.AlphaPreviewHalf | ImGuiColorEditFlags.NoInputs);
        ImGui.SameLine();
        if (ImGui.Button(T("Default", "Сброс") + "##" + label)) {
            color = initial;
            changed = true;
        }
        ImGui.SameLine();
        ImGui.TextUnformatted(label);
        ImGui.EndGroup();
        return changed;
    }
}

public class ConfigurationWindow : Window
{
    private readonly TabBar tabBar = new("mappy_tab_bar", [
        new IconConfigurationTab(),
        new MapFunctionsTab(),
        new StyleOptionsTab(),
        new PlayerOptionsTab(),
        new LanguageTab(),
    ]);

    public ConfigurationWindow() : base("Mappy Atlas###Mappy Configuration Window", new Vector2(680.0f, 600.0f))
    {
        System.CommandManager.RegisterCommand(new CommandHandler
        {
            Delegate = _ => System.ConfigWindow.Toggle(), ActivationPath = "/",
        });
    }

    protected override void DrawContents() => tabBar.Draw();
}

internal sealed class LanguageTab : ITabItem
{
    public string Name => "Language / Язык";
    public bool Disabled => false;

    public void Draw()
    {
        ImGuiTweaks.Header(T("Settings language", "Язык настроек"));
        var cfg = System.SystemConfig;
        if (ImGui.RadioButton("English", !cfg.RussianSettings) && cfg.RussianSettings) {
            cfg.RussianSettings = false;
            SystemConfig.Save();
        }
        if (ImGui.RadioButton("Русский", cfg.RussianSettings) && !cfg.RussianSettings) {
            cfg.RussianSettings = true;
            SystemConfig.Save();
        }
        ImGui.TextWrapped(T("Only changes the settings interface. Map names follow the game language.",
            "Меняет только язык настроек. Названия на карте берутся из игры."));
    }
}

public class MapFunctionsTab : ITabItem
{
    public string Name => T("Map Functions###Map Functions", "Карта###Map Functions");

    public bool Disabled => false;

    public void Draw()
    {
        ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X * .46f);
        var configChanged = false;

        ImGuiTweaks.Header(T("Zoom Options", "Масштаб"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Use Linear Zoom", "Линейный зум"), ref System.SystemConfig.UseLinearZoom);
            Hint("Add a fixed amount per wheel step instead of a percentage.", "Каждый шаг колеса меняет масштаб на фиксированную величину вместо процента.");
            configChanged |= ImGui.Checkbox(T("Scale icons with zoom", "Масштабировать значки"), ref System.SystemConfig.ScaleWithZoom);
            Hint("Resize markers as the map zoom changes.", "Размер значков зависит от приближения карты.");
            configChanged |= ImGui.Checkbox(T("Scale text labels with zoom", "Масштабировать подписи"), ref System.SystemConfig.ScaleTextWithZoom);
            Hint("Resize map text as you zoom.", "Размер подписей зависит от приближения карты.");

            ImGuiHelpers.ScaledDummy(5.0f);

            configChanged |= ImGui.Checkbox(T("Auto Zoom", "Автозум"), ref System.SystemConfig.AutoZoom);
            Hint("Choose the opening zoom based on map size.", "Начальное приближение зависит от размера карты.");
            configChanged |= ImGui.SliderFloat(T("Auto Zoom Scale Factor", "Множитель автозума"), ref System.SystemConfig.AutoZoomScaleFactor, 0.20f, 2.00f);
            Hint("1 means 100% of automatic zoom, 2 means 200%.", "1 соответствует 100% автоматического масштаба, 2 — 200%.");
            configChanged |= ImGui.SliderFloat(T("Quest click zoom", "Зум по заданию"), ref System.SystemConfig.QuestClickZoom, .75f, 4f);
            Hint("Set the zoom used when clicking a quest marker.", "Масштаб при переходе к цели задания по щелчку.");
            configChanged |= ImGui.Checkbox(T("Quest icon glow", "Свечение заданий"), ref System.SystemConfig.QuestGlow);
            Hint("Animate the glow around quest icons.", "Подсвечивает значки заданий пульсирующим ореолом.");

            ImGuiHelpers.ScaledDummy(5.0f);

            configChanged |= ImGui.SliderFloat(T("Zoom Speed", "Шаг зума"), ref System.SystemConfig.ZoomSpeed, 0.001f, 0.500f);
            Hint("Higher values zoom faster per wheel step.", "Чем выше значение, тем сильнее приближение за шаг колеса.");
            configChanged |= ImGui.SliderFloat(T("Icon Scale", "Размер значков"), ref System.SystemConfig.IconScale, 0.10f, 3.0f);
            Hint("Adjust marker size across the map.", "Общий множитель размера значков карты.");
            configChanged |= ImGui.SliderFloat(T("Region quest / teleport size", "Задания и телепорты"), ref System.SystemConfig.RegionPriorityScale, 1f, 2f);
            Hint("Enlarge quest and teleport icons on region maps.", "Увеличивает значки заданий и телепортов на карте региона.");
            configChanged |= ImGui.SliderFloat(T("Zone label size", "Подписи локаций"), ref System.SystemConfig.ZoneLabelScale, 0.45f, 1.50f);
            Hint("Resize zone names on overview maps.", "Меняет размер названий локаций на обзорных картах.");
            ImGuiTweaks.Header(T("Map transitions", "Переходы между картами"));
            var cfg = System.SystemConfig;
            var original = cfg.SavedTransitions ?? cfg.CaptureTransitions();
            configChanged |= ImGui.SliderFloat(T("Local blend range", "Диапазон смешивания"), ref System.SystemConfig.ZoomBlendWidth, .10f, .75f);
            Hint("Widen the zoom interval where local and regional layers overlap.", "Чем выше значение, тем дольше при приближении видны оба слоя карты.");
            configChanged |= ImGui.Checkbox(T("Center and highlight entrance", "Подсветить вход"), ref System.SystemConfig.FocusEntrance);
            Hint("Center the destination map on the entrance and show a pulse.", "При переходе к другой карте центрирует и подсвечивает точку входа.");
            configChanged |= ImGui.Checkbox(T("Remember zoom per map", "Запоминать зум"), ref System.SystemConfig.RememberMapZoom);
            Hint("Restore the last zoom for each map when available.", "Восстанавливает сохранённый масштаб отдельно для каждой карты.");
            configChanged |= ImGui.SliderFloat(T("Local to region", "Локация → регион"), ref System.SystemConfig.LocalExit, .15f, .90f);
            Hint("Zoom-out threshold for directly opened local maps.\nAfter zooming in from a region, the entry scale sets the return point.\nThis value can then affect blending instead.", "Порог отдаления для карты, открытой напрямую.\nПри приближении из региона возврат зависит от масштаба входа.\nВ этом случае ползунок может влиять только на смешивание слоёв.");
            configChanged |= ImGui.SliderFloat(T("Region to local", "Регион → локация"), ref System.SystemConfig.RegionEnter, 1f, 2.5f);
            Hint("Zoom in over a zone to enter it at this scale.\nAn immediate reverse wheel step can restore the previous view.", "Приближайте карту над локацией до этого масштаба.\nПервый обратный шаг колеса может вернуть предыдущий вид.");
            configChanged |= ImGui.SliderFloat(T("Region to world (fit)", "Регион → мир"), ref System.SystemConfig.RegionFit, 0.90f, 1.50f);
            Hint("Multiply the fit scale. Zoom out once more at minimum to see the world.\nRegions opened from the world use full fit until you leave.", "Множитель масштаба вписывания. На минимуме отдалите ещё на шаг.\nПри входе с карты мира регион вписывается целиком до смены карты.");

            if (ImGui.Button(T("Restore defaults", "Вернуть по умолчанию"))) {
                cfg.ApplyTransitions(new SystemConfig().CaptureTransitions());
                configChanged = true;
            }
            Hint("Reset only map transitions to the original defaults.", "Сбрасывает только переходы к исходным настройкам.");
            ImGui.SameLine();
            if (ImGui.Button(T("Restore saved", "Вернуть сохранённые"))) {
                cfg.ApplyTransitions(original);
                configChanged = true;
            }
            Hint("Restore your saved transitions, initially the values before editing.",
                "Возвращает сохранённые переходы. Изначально это значения до первого изменения.");
            ImGui.SameLine();
            if (ImGui.Button(T("Save preset", "Сохранить набор"))) {
                cfg.SavedTransitions = cfg.CaptureTransitions();
                configChanged = true;
            }
            Hint("Replace the saved transitions with the current values.", "Заменяет сохранённый набор текущими параметрами переходов.");
            if (cfg.SavedTransitions == null && cfg.CaptureTransitions() != original)
                cfg.SavedTransitions = original;
        }

        ImGuiTweaks.Header(T("When Opening Map", "При открытии карты"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Follow On Open", "Следить за игроком"), ref System.SystemConfig.FollowOnOpen);
            Hint("Start following your character when opening the map.", "При открытии карты включает слежение за персонажем.");

            ImGuiHelpers.ScaledDummy(5.0f);

            DrawCenterModeRadio();
        }

        ImGuiTweaks.Header(T("Transport", "Транспорт"));
        configChanged |= ImGui.Checkbox(T("Show transport routes", "Показывать маршруты транспорта"), ref System.SystemConfig.ShowTransportRoutes);
        Hint("Show schematic routes to stops or exits on this map.", "Показывает схему пути до остановки или выхода с карты.");
        using (ImRaii.Disabled(!System.SystemConfig.ShowTransportRoutes)) {
            configChanged |= ImGui.Checkbox(T("Transport dots on region maps", "Точки транспорта на карте региона"), ref System.SystemConfig.ShowRegionalTransportDots);
            Hint("Gold dots mark chocobos, blue dots mark boats and purple dots mark airships. Hide regional dots and lines together.",
                "Золотые точки — чокобо, голубые — водный транспорт, фиолетовые — воздушные корабли. Скрывает точки вместе с линиями на карте региона.");
        }
        using (ImRaii.Disabled(!System.SystemConfig.ShowTransportRoutes || !System.SystemConfig.ShowRegionalTransportDots)) {
            configChanged |= ImGui.Checkbox(T("Only on hover", "Только при наведении"), ref System.SystemConfig.RoutesOnHover);
            Hint("Hover over a stop to isolate its routes. The list stays visible while choosing a destination.",
                "Наведите на остановку, чтобы увидеть её маршруты. Линии остаются при выборе направления.");
        }

        ImGuiTweaks.Header(T("Link Behaviors", "Ссылки на карту"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Center on Flags", "Метки"), ref System.SystemConfig.CenterOnFlag);
            Hint("Center on a flag opened from a link.", "При открытии ссылки помещает метку в центр карты.");
            configChanged |= ImGui.Checkbox(T("Center on Gathering Areas", "Места сбора"), ref System.SystemConfig.CenterOnGathering);
            Hint("Center on the linked gathering area.", "При открытии ссылки показывает место сбора в центре.");
            configChanged |= ImGui.Checkbox(T("Center on Quest", "Задания"), ref System.SystemConfig.CenterOnQuest);
            Hint("Center on the linked quest objective.", "При открытии ссылки показывает цель задания в центре.");
        }

        ImGuiTweaks.Header(T("Misc Options", "Прочее"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Show Misc Tooltips", "Доп. подсказки"), ref System.SystemConfig.ShowMiscTooltips);
            Hint("Show extra information on marker hover.", "Показывает дополнительные сведения при наведении на значки.");
            configChanged |= ImGui.Checkbox(T("Lock Map on Center", "Фиксировать центр"), ref System.SystemConfig.LockCenterOnMap);
            Hint("Keep the map centered when zooming.", "При изменении масштаба сохраняет центр карты.");
            configChanged |= ImGui.Checkbox(T("Show Other Players", "Другие игроки"), ref System.SystemConfig.ShowPlayers);
            Hint("Display markers for other players.", "Показывает на карте значки других игроков.");
            configChanged |= ImGui.Checkbox(T("Disable Map Focus on Appear", "Не перехватывать фокус"), ref System.SystemConfig.NoFocusOnAppear);
            Hint("Keep the active window focused when the map appears.", "При открытии карты оставляет фокус на текущем окне.");
            configChanged |= ImGui.Checkbox(T("Mute map sounds", "Без звука карты"),
                ref System.SystemConfig.SuppressNativeMapOpenSound);
            Hint("Mute the native map opening and closing sounds.", "Отключает игровой звук открытия и закрытия карты.");


            ImGuiHelpers.ScaledDummy(5.0f);

            configChanged |= ImGui.Checkbox(T("Show Text Labels", "Подписи на карте"), ref System.SystemConfig.ShowTextLabels);
            Hint("Display map location names.", "Показывает названия мест на карте.");
            configChanged |= ImGui.DragFloat(T("Large Label Scale", "Крупные подписи"), ref System.SystemConfig.LargeAreaTextScale, 0.01f, 1.0f, 4.0f);
            Hint("Resize large area names.", "Размер названий крупных областей.");
            configChanged |= ImGui.DragFloat(T("Small Label Scale", "Мелкие подписи"), ref System.SystemConfig.SmallAreaTextScale, 0.01f, 0.5f, 3.0f);
            Hint("Resize smaller place names.", "Размер названий небольших мест.");

            ImGuiHelpers.ScaledDummy(5.0f);

            configChanged |= ImGui.Checkbox(T("Show Fog of War", "Туман войны"), ref System.SystemConfig.ShowFogOfWar);
            Hint("Show fog over unexplored areas.", "Затемняет неисследованные участки.");

            ImGuiHelpers.ScaledDummy(5.0f);

            configChanged |= ImGui.Checkbox(T("Debug Mode", "Режим отладки"), ref System.SystemConfig.DebugMode);
            Hint("Show diagnostic information for troubleshooting.", "Показывает диагностические сведения для поиска ошибок.");
        }

        ImGuiTweaks.Header(T("Toolbar", "Панель инструментов"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Always Show", "Показывать всегда"), ref System.SystemConfig.AlwaysShowToolbar);
            Hint("Keep the toolbar visible without hovering.", "Панель остаётся видимой без наведения мыши.");
            configChanged |= ImGui.Checkbox(T("Show On Hover", "При наведении"), ref System.SystemConfig.ShowToolbarOnHover);
            Hint("Reveal the toolbar when hovered.", "Показывает панель при наведении мыши.");

            ImGuiHelpers.ScaledDummy(5.0f);
            configChanged |= ImGui.DragFloat(T("Opacity##toolbar", "Непрозрачность##toolbar"), ref System.SystemConfig.ToolbarFade, 0.01f, 0.0f, 1.0f);
            Hint("Set toolbar opacity from transparent to opaque.", "Видимость панели от прозрачной до непрозрачной.");
        }

        ImGuiTweaks.Header(T("Coordinates", "Координаты"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Show Coordinate Bar", "Строка координат"), ref System.SystemConfig.ShowCoordinateBar);
            Hint("Display coordinates on the map.", "Показывает строку с координатами карты.");

            ImGuiHelpers.ScaledDummy(5.0f);
            configChanged |= SettingColor(T("Text Color", "Цвет текста"), ref System.SystemConfig.CoordinateTextColor, KnownColor.White.Vector());
            Hint("Change the color of coordinate numbers.", "Цвет чисел в строке координат.");

            ImGuiHelpers.ScaledDummy(5.0f);
            configChanged |= ImGui.DragFloat(T("Opacity##coordinatebar", "Непрозрачность##coordinatebar"), ref System.SystemConfig.CoordinateBarFade, 0.01f, 0.0f, 1.0f);
            Hint("Adjust coordinate bar opacity.", "Видимость строки координат.");
        }

        ImGui.PopItemWidth();
        if (configChanged) {
            SystemConfig.Save();
        }
    }

    private void DrawCenterModeRadio()
    {
        var enumObject = System.SystemConfig.CenterOnOpen;
        var firstLine = true;

        foreach (Enum enumValue in Enum.GetValues(enumObject.GetType())) {
            if (!firstLine) ImGui.SameLine();

            if (ImGui.RadioButton(Option(enumValue.GetDescription()), enumValue.Equals(enumObject))) {
                System.SystemConfig.CenterOnOpen = (CenterTarget)enumValue;
                SystemConfig.Save();
            }

            Hint("Choose what to center when opening the map.", "Выберите, на чём центрировать карту при открытии.");
            firstLine = false;
        }

        ImGui.SameLine();
        ImGui.Text(T("Center on Open", "Центр при открытии"));
    }
}

public class StyleOptionsTab : ITabItem
{
    public string Name => T("Style###Style", "Оформление###Style");

    public bool Disabled => false;

    public void Draw()
    {
        ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X * .46f);
        var configChanged = false;

        ImGuiTweaks.Header(T("Window Options", "Параметры окна"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Keep Open", "Оставлять открытой"), ref System.SystemConfig.KeepOpen);
            Hint("Keep the map open when the game would close it.", "Оставляет карту открытой при автоматическом закрытии игрой.");
            configChanged |= ImGui.Checkbox(T("Lock Window Position", "Закрепить окно"), ref System.SystemConfig.LockWindow);
            Hint("Prevent accidental window movement.", "Защищает от случайного перемещения окна.");
            configChanged |= ImGui.Checkbox(T("Hide Window Frame", "Скрыть рамку"), ref System.SystemConfig.HideWindowFrame);
            Hint("Remove the frame around the map window.", "Убирает рамку окна карты.");
            configChanged |= ImGui.Checkbox(T("Hide Window Background", "Скрыть фон"), ref System.SystemConfig.HideWindowBackground);
            Hint("Hide the background behind the map.", "Убирает фон окна под картой.");
            configChanged |= ImGui.Checkbox(T("Shift + drag to move", "Перемещение с Shift"), ref System.SystemConfig.EnableShiftDragMove);
            Hint("Hold Shift and drag to reposition the window.", "Удерживайте Shift и перетаскивайте окно мышью.");
        }

        ImGuiTweaks.Header(T("Window Hiding", "Скрытие окна"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Hide With Game GUI", "Вместе с интерфейсом"), ref System.SystemConfig.HideWithGameGui);
            Hint("Hide the map when the game UI is hidden.", "Скрывает карту вместе с интерфейсом игры.");
            configChanged |= ImGui.Checkbox(T("Hide Between Areas", "При смене локации"), ref System.SystemConfig.HideBetweenAreas);
            Hint("Hide the map while loading another area.", "Скрывает карту на время загрузки локации.");
            configChanged |= ImGui.Checkbox(T("Hide in Combat", "В бою"), ref System.SystemConfig.HideInCombat);
            Hint("Hide the map during combat.", "Скрывает карту на время боя.");
        }

        ImGuiTweaks.Header(T("Window Title", "Заголовок окна"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Show Region Text", "Регион"), ref System.SystemConfig.ShowRegionLabel);
            Hint("Include the region name in the title.", "Добавляет регион в заголовок карты.");
            configChanged |= ImGui.Checkbox(T("Show Map Text", "Карта"), ref System.SystemConfig.ShowMapLabel);
            Hint("Include the map name in the title.", "Добавляет название карты в заголовок.");
            configChanged |= ImGui.Checkbox(T("Show Area Text", "Область"), ref System.SystemConfig.ShowAreaLabel);
            Hint("Include the area name in the title.", "Добавляет область в заголовок карты.");
            configChanged |= ImGui.Checkbox(T("Show Sub-Area Text", "Подобласть"), ref System.SystemConfig.ShowSubAreaLabel);
            Hint("Include the sub-area in the title.", "Добавляет подобласть в заголовок карты.");
        }

        ImGuiTweaks.Header(T("Window Location", "Расположение окна"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.DragFloat2(T("Window Position", "Положение окна"), ref System.SystemConfig.WindowPosition);
            Hint("Horizontal and vertical window coordinates.", "Горизонтальная и вертикальная координаты окна.");
            configChanged |= ImGui.DragFloat2(T("Window Size", "Размер окна"), ref System.SystemConfig.WindowSize);
            Hint("Width and height of the map window.", "Ширина и высота окна карты.");
        }

        ImGuiTweaks.Header(T("Fade Options", "Прозрачность окна"));
        using (ImRaii.PushIndent()) {
            using (var columns = ImRaii.Table("fade_options_toggles", 2)) {
                if (!columns) return;

                var value = System.SystemConfig.FadeMode;
                ImGui.TableNextColumn();

                foreach (Enum enumValue in Enum.GetValues(value.GetType())) {
                    var isFlagSet = value.HasFlag(enumValue);
                    if (ImGuiComponents.ToggleButton(enumValue.ToString(), ref isFlagSet)) {
                        var sourceValue = Convert.ToInt32(value);
                        var targetValue = Convert.ToInt32(enumValue);

                        if (value.HasFlag(enumValue)) {
                            System.SystemConfig.FadeMode = (FadeMode)Enum.ToObject(value.GetType(), sourceValue & ~targetValue);
                        }
                        else {
                            System.SystemConfig.FadeMode = (FadeMode)Enum.ToObject(value.GetType(), sourceValue | targetValue);
                        }

                        configChanged = true;
                    }

                    FadeHint();
                    ImGui.SameLine();
                    ImGui.TextUnformatted(Option(enumValue.GetDescription()));
                    FadeHint();

                    ImGui.TableNextColumn();
                }
            }

            configChanged |= ImGui.DragFloat(T("Fade Opacity", "Непрозрачность"), ref System.SystemConfig.FadePercent, 0.01f, 0.05f, 1.0f);
            Hint("Opacity while a selected fade condition applies.", "Видимость окна при выполнении выбранных условий.");
        }

        ImGuiTweaks.Header(T("Area Style", "Оформление зон"));
        using (ImRaii.PushIndent()) {
            configChanged |= SettingColor(T("Area Color", "Заливка зоны"), ref System.SystemConfig.AreaColor, KnownColor.CornflowerBlue.Vector() with { W = 0.33f });
            Hint("Fill color for standard map areas.", "Цвет заливки обычных зон на карте.");
            configChanged |= SettingColor(T("Area Outline Color", "Контур зоны"), ref System.SystemConfig.AreaOutlineColor,
                KnownColor.CornflowerBlue.Vector() with { W = 0.30f });
            Hint("Border color for standard map areas.", "Цвет границы обычных зон на карте.");
        }

        ImGui.PopItemWidth();
        if (configChanged) {
            if (System.MapWindow.SizeConstraints is { } constraints) {
                System.SystemConfig.WindowSize.X = MathF.Max(System.SystemConfig.WindowSize.X, constraints.MinimumSize.X);
                System.SystemConfig.WindowSize.Y = MathF.Max(System.SystemConfig.WindowSize.Y, constraints.MinimumSize.Y);
            }

            System.MapWindow.RefreshTitle();
            SystemConfig.Save();
        }
    }
}

public class PlayerOptionsTab : ITabItem
{
    public string Name => T("Player###Player", "Игрок###Player");

    public bool Disabled => false;

    public void Draw()
    {
        ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X * .46f);
        var configChanged = false;

        ImGuiTweaks.Header(T("Cone Options", "Сектор направления"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Scale Player Cone", "Масштабировать сектор"), ref System.SystemConfig.ScalePlayerCone);
            Hint("Resize the direction cone with map zoom.", "Меняет размер сектора направления при зуме.");

            ImGuiHelpers.ScaledDummy(5.0f);
            configChanged |= ImGui.DragFloat(T("Cone Size", "Размер сектора"), ref System.SystemConfig.ConeSize, 0.25f);
            Hint("Adjust the length of the direction cone.", "Длина сектора направления взгляда.");

            ImGuiHelpers.ScaledDummy(5.0f);
            configChanged |= SettingColor(T("Cone Color", "Заливка сектора"), ref System.SystemConfig.PlayerConeColor, KnownColor.CornflowerBlue.Vector() with { W = 0.33f });
            Hint("Change the direction cone fill.", "Цвет внутри сектора направления.");
            configChanged |= SettingColor(T("Cone Outline Color", "Контур сектора"), ref System.SystemConfig.PlayerConeOutlineColor,
                KnownColor.CornflowerBlue.Vector() with { W = 1.00f });
            Hint("Change the direction cone border.", "Цвет границы сектора направления.");
        }

        ImGuiTweaks.Header(T("Radar Options", "Радар"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Show Radar Radius", "Радиус радара"), ref System.SystemConfig.ShowRadar);
            Hint("Draw a range circle around your character.", "Показывает окружность радара вокруг персонажа.");
            configChanged |= ImGui.Checkbox(T("Show in Duties", "В инстансах"), ref System.SystemConfig.ShowRadarInDuties);
            Hint("Allow the radar inside duties.", "Разрешает показ радара в инстансах.");

            ImGuiHelpers.ScaledDummy(5.0f);

            configChanged |= SettingColor(T("Radar Area Color", "Заливка радара"), ref System.SystemConfig.RadarColor, KnownColor.Gray.Vector() with { W = 0.10f });
            Hint("Set the fill inside the radar circle.", "Цвет внутри окружности радара.");
            configChanged |= SettingColor(T("Radar Outline Color", "Контур радара"), ref System.SystemConfig.RadarOutlineColor, KnownColor.Gray.Vector() with { W = 0.30f });
            Hint("Set the radar circle border color.", "Цвет границы радара.");
        }

        ImGuiTweaks.Header(T("Player Icon Options", "Значок персонажа"));
        using (ImRaii.PushIndent()) {
            configChanged |= ImGui.Checkbox(T("Show Player Icon", "Значок персонажа"), ref System.SystemConfig.ShowPlayerIcon);
            Hint("Mark your position on the map.", "Отмечает ваше положение на карте.");

            ImGuiHelpers.ScaledDummy(5.0f);
            configChanged |= ImGui.DragFloat(T("Player Icon Size", "Размер персонажа"), ref System.SystemConfig.PlayerIconScale, 0.05f);
            Hint("Resize your own player marker.", "Размер значка вашего персонажа.");
        }

        ImGui.PopItemWidth();
        if (configChanged) {
            SystemConfig.Save();
        }
    }
}

public class IconConfigurationTab : ITabItem
{
    public string Name => T("Icon Settings###Icon Settings", "Значки###Icon Settings");

    public bool Disabled => false;

    private IconSetting? currentSetting;

    public void Draw()
    {
        using (var leftChild = ImRaii.Child("left_child", new Vector2(48.0f * ImGuiHelpers.GlobalScale + ImGui.GetStyle().ItemSpacing.X, ImGui.GetContentRegionAvail().Y))) {
            if (leftChild) {
                using var selectionList = ImRaii.ListBox("iconSelection", ImGui.GetContentRegionAvail());

                foreach (var (iconId, settings) in System.IconConfig.IconSettingMap.OrderBy(pairData => pairData.Key)) {
                    if (iconId is 0) continue;
                    if (DrawHelpers.IsDisallowedIcon(iconId)) continue;

                    var texture = Service.TextureProvider.GetFromGameIcon(iconId).GetWrapOrEmpty();
                    var cursorStart = ImGui.GetCursorScreenPos();
                    if (ImGui.Selectable($"##iconSelect{iconId}", currentSetting == settings, ImGuiSelectableFlags.None, ImGuiHelpers.ScaledVector2(32.0f, 32.0f))) {
                        currentSetting = currentSetting == settings ? null : settings;
                    }

                    ImGui.SetCursorScreenPos(cursorStart);
                    ImGui.Image(texture.Handle, texture.Size / 2.0f * ImGuiHelpers.GlobalScale);
                }
            }
        }

        ImGui.SameLine();

        using (var rightChild = ImRaii.Child("right_child", ImGui.GetContentRegionAvail(), false, ImGuiWindowFlags.NoScrollbar)) {
            if (rightChild) {
                if (currentSetting is null) {
                    using var textColor = ImRaii.PushColor(ImGuiCol.Text, KnownColor.Orange.Vector());

                    ImGui.SetCursorPosY(ImGui.GetContentRegionAvail().Y / 2.0f);
                    ImGuiHelpers.CenteredText(T("Select an Icon to Edit Settings", "Выберите значок слева"));
                }
                else {
                    // Draw background texture
                    var settingsChanged = false;
                    var texture = Service.TextureProvider.GetFromGameIcon(currentSetting.IconId).GetWrapOrEmpty();
                    var smallestAxis = MathF.Min(ImGui.GetContentRegionAvail().X, ImGui.GetContentRegionAvail().Y);

                    if (ImGui.GetContentRegionAvail().X > ImGui.GetContentRegionAvail().Y) {
                        var remainingSpace = ImGui.GetContentRegionAvail().X - smallestAxis;
                        ImGui.SetCursorPosX(remainingSpace / 2.0f);
                    }

                    ImGui.Image(texture.Handle, new Vector2(smallestAxis, smallestAxis), Vector2.Zero, Vector2.One, new Vector4(1.0f, 1.0f, 1.0f, 0.20f));
                    ImGui.SetCursorPos(Vector2.Zero);

                    // Draw settings
                    ImGuiTweaks.Header(T("Configure Marker #", "Настройки значка №") + currentSetting.IconId);
                    using (ImRaii.PushIndent()) {
                        settingsChanged |= ImGui.Checkbox(T("Hide Icon", "Скрыть значок"), ref currentSetting.Hide);
                        Hint("Hide all markers of this type.", "Скрывает все значки выбранного типа.");
                        settingsChanged |= ImGui.Checkbox(T("Allow Tooltip", "Подсказка"), ref currentSetting.AllowTooltip);
                        Hint("Show information when hovering over this icon.", "Показывает информацию при наведении на этот значок.");
                        settingsChanged |= ImGui.Checkbox(T("Allow Click Interaction", "Действие по клику"), ref currentSetting.AllowClick);
                        Hint("Allow clicks on this marker type.", "Разрешает действия по нажатию на значок этого типа.");

                        ImGuiHelpers.ScaledDummy(5.0f);
                        settingsChanged |= SettingColor(T("Color", "Цвет"), ref currentSetting.Color, KnownColor.White.Vector());
                        Hint("Tint this marker type. White preserves its colors.", "Оттенок выбранного значка. Белый сохраняет исходные цвета.");

                        ImGuiHelpers.ScaledDummy(5.0f);
                        settingsChanged |= ImGui.DragFloat(T("Icon Scale", "Размер значка"), ref currentSetting.Scale, 0.01f, 0.05f, 20.0f);
                        Hint("Resize only this type of marker.", "Множитель размера только для выбранного типа значков.");
                    }

                    ImGui.SetCursorPosY(ImGui.GetContentRegionMax().Y - 25.0f * ImGuiHelpers.GlobalScale);
                    if (ImGui.Button(T("Reset to Default", "Сбросить значок"), new Vector2(ImGui.GetContentRegionAvail().X, 25.0f * ImGuiHelpers.GlobalScale))) {
                        currentSetting.Reset();
                        System.IconConfig.Save();
                    }

                    Hint("Reset this marker type only.", "Сбрасывает только выбранный тип значков.");
                    if (settingsChanged) {
                        System.IconConfig.Save();
                    }
                }
            }
        }
    }
}







