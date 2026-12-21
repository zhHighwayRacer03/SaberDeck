using System.Collections.Generic;
using System.Linq;
using BeatSaberMarkupLanguage.Attributes;
using HMUI;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>Two rows of tabs (6 short ones on top, 5 longer ones below). Each row is a text segmented control; selecting a tab in one row clears the other
    /// row and shows exactly one content panel.</summary>
    internal sealed partial class SaberDeckViewController
    {
        [UIComponent("tabRow1")] private TextSegmentedControl? _tabRow1 = null;
        [UIComponent("tabRow2")] private TextSegmentedControl? _tabRow2 = null;

        private const int Row1Count = 6;
        private int _currentTab;

        private GameObject?[] TabPanels => new[]
        {
            _tabDashboard, _tabQuick, _tabScenes, _tabAudio, _tabSources, _tabOutputs,
            _tabActions, _tabAutomation, _tabDisplay, _tabSettings, _tabAbout,
        };

        private string[] TabTitles => new[]
        {
            TabDashboard, TabQuick, TabScenes, TabAudio, TabSources, TabOutputs,
            TabActions, TabAutomation, TabDisplay, TabSettings, TabAbout,
        };

        [UIValue("TabRow1Names")] private List<object> TabRow1Names => new List<object>(TabTitles.Take(Row1Count));
        [UIValue("TabRow2Names")] private List<object> TabRow2Names => new List<object>(TabTitles.Skip(Row1Count));

        [UIAction("TabRow1Selected")] private void TabRow1Selected(SegmentedControl control, int index) => ShowTab(index);
        [UIAction("TabRow2Selected")] private void TabRow2Selected(SegmentedControl control, int index) => ShowTab(Row1Count + index);

        private void ShowTab(int index)
        {
            var panels = TabPanels;
            if (index < 0 || index >= panels.Length) index = 0;
            _currentTab = index;
            for (int i = 0; i < panels.Length; i++)
                if (panels[i] != null) panels[i]!.SetActive(i == index);
            // Highlight the chosen tab in its row and nothing in the other row.
            Highlight(_tabRow1, index < Row1Count ? index : -1);
            Highlight(_tabRow2, index >= Row1Count ? index - Row1Count : -1);
            RefreshAll();
        }

        private static void Highlight(TextSegmentedControl? row, int cell)
        {
            if (row == null) return;
            if (cell >= 0)
            {
                row.SelectCellWithNumber(cell);
                return;
            }
            // No "clear selection" in the game's control: un-highlight every cell without raising events.
            foreach (var c in row.cells)
                c.SetSelected(false, SelectableCell.TransitionType.Instant, row, false);
        }

        /// <summary>Re-labels both rows in the current language and keeps the visible tab.</summary>
        private void RefreshTabTexts()
        {
            var titles = TabTitles;
            if (_tabRow1 != null) _tabRow1.SetTexts(titles.Take(Row1Count).ToList(), null);
            if (_tabRow2 != null) _tabRow2.SetTexts(titles.Skip(Row1Count).ToList(), null);
            ShowTab(_currentTab);
        }
    }
}
