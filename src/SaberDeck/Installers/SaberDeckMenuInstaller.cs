using SaberDeck.UI;
using Zenject;

namespace SaberDeck.Installers
{
    internal sealed class SaberDeckMenuInstaller : Installer
    {
        public override void InstallBindings()
        {
            Container.Bind<SaberDeckViewController>().FromNewComponentAsViewController().AsSingle();
            Container.Bind<SaberDeckFlowCoordinator>().FromNewComponentOnNewGameObject().AsSingle();
            Container.BindInterfacesTo<MenuButtonRegistrar>().AsSingle();
            Container.BindInterfacesTo<ModSettingsAbout>().AsSingle();
            // Optional copies of the pause panel and HUD in the main menu.
            Container.Bind<PauseMenuViewController>().FromNewComponentAsViewController().AsSingle();
            Container.Bind<HudViewController>().FromNewComponentAsViewController().AsSingle();
            Container.BindInterfacesTo<MenuOverlays>().AsSingle();
        }
    }
}
