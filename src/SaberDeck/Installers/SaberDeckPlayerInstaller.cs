using SaberDeck.Platform;
using SaberDeck.UI;
using Zenject;

namespace SaberDeck.Installers
{
    /// <summary>Solo/campaign gameplay: pause-menu panel and automation hooks. Multiplayer has no pause menu and is not touched.</summary>
    internal sealed class SaberDeckPlayerInstaller : Installer
    {
        public override void InstallBindings()
        {
            Container.Bind<PauseMenuViewController>().FromNewComponentAsViewController().AsSingle();
            Container.BindInterfacesTo<PauseMenuPanel>().AsSingle();
            Container.Bind<HudViewController>().FromNewComponentAsViewController().AsSingle();
            Container.BindInterfacesTo<HudPanel>().AsSingle();
            Container.BindInterfacesTo<AutomationGameHooks>().AsSingle();
            Container.BindInterfacesTo<SongChapterHook>().AsSingle();
        }
    }
}
