using System;
using BeatSaberMarkupLanguage.MenuButtons;
using HMUI;
using SaberDeck.Core.Localization;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Adds the "SaberDeck" button to the BSML mod menu (left screen of the main menu).</summary>
    internal sealed class MenuButtonRegistrar : IInitializable, IDisposable
    {
        private readonly MenuButtons _menuButtons;
        private readonly MainFlowCoordinator _mainFlowCoordinator;
        private readonly SaberDeckFlowCoordinator _flowCoordinator;
        private readonly LanguageService _language;
        private readonly Localizer _loc;
        private MenuButton? _button;

        public MenuButtonRegistrar(MenuButtons menuButtons, MainFlowCoordinator mainFlowCoordinator,
            SaberDeckFlowCoordinator flowCoordinator, LanguageService language, Localizer loc)
        {
            _menuButtons = menuButtons;
            _mainFlowCoordinator = mainFlowCoordinator;
            _flowCoordinator = flowCoordinator;
            _language = language;
            _loc = loc;
        }

        public void Initialize()
        {
            _language.Refresh();
            _button = new MenuButton(_loc.Get("menu.button"), _loc.Get("menu.hint"), Present, true);
            _menuButtons.RegisterButton(_button);
        }

        private void Present()
        {
            _mainFlowCoordinator.PresentFlowCoordinator(_flowCoordinator, null, ViewController.AnimationDirection.Horizontal, false, false);
        }

        public void Dispose()
        {
            if (_button != null) _menuButtons.UnregisterButton(_button);
            _button = null;
        }
    }
}
