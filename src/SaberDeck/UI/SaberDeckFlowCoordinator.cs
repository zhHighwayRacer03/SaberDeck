using HMUI;
using SaberDeck.Core.Localization;
using Zenject;

namespace SaberDeck.UI
{
    internal sealed class SaberDeckFlowCoordinator : FlowCoordinator
    {
        private SaberDeckViewController _main = null!;
        private MainFlowCoordinator _mainFlowCoordinator = null!;
        private Localizer _loc = null!;
        private LanguageService _language = null!;

        [Inject]
        public void Construct(SaberDeckViewController main, MainFlowCoordinator mainFlowCoordinator, Localizer loc, LanguageService language)
        {
            _main = main;
            _mainFlowCoordinator = mainFlowCoordinator;
            _loc = loc;
            _language = language;
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            _language.Refresh();
            SetTitle(_loc.Get("flow.title"), ViewController.AnimationType.In);
            if (firstActivation)
            {
                showBackButton = true;
                ProvideInitialViewControllers(_main, null, null, null, null);
            }
        }

        protected override void BackButtonWasPressed(ViewController topViewController)
        {
            _mainFlowCoordinator.DismissFlowCoordinator(this, ViewController.AnimationDirection.Horizontal, null, false);
        }
    }
}
