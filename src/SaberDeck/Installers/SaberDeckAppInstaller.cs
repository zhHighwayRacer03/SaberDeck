using SaberDeck.Core.Actions;
using SaberDeck.Core.Automation;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using Zenject;

namespace SaberDeck.Installers
{
    /// <summary>App-lifetime bindings: the OBS connection survives menu/game scene changes and is
    /// disposed (closed) when the game exits.</summary>
    internal sealed class SaberDeckAppInstaller : Installer
    {
        private readonly ConfigStore _config;
        private readonly SecretStore _secrets;
        private readonly ILog _log;

        public SaberDeckAppInstaller(ConfigStore config, SecretStore secrets, ILog log)
        {
            _config = config;
            _secrets = secrets;
            _log = log;
        }

        public override void InstallBindings()
        {
            Container.BindInstance(_config).AsSingle();
            Container.BindInstance(_secrets).AsSingle();
            Container.Bind<ILog>().FromInstance(_log).AsSingle();
            Container.Bind<Localizer>().FromInstance(new Localizer(EmbeddedResources.LocalizationTable, _log)).AsSingle();
            Container.BindInterfacesAndSelfTo<LanguageService>().AsSingle();

            var connection = new ObsConnectionManager(ConnectionSettingsFactory.Create(_config, _secrets), _log);
            Container.BindInterfacesAndSelfTo<ObsConnectionManager>().FromInstance(connection).AsSingle();
            Container.BindInterfacesAndSelfTo<ObsController>().AsSingle();
            Container.BindInterfacesTo<AutoConnectStarter>().AsSingle();
            Container.Bind<ActionsService>().AsSingle();
            Container.Bind<AutomationEngine>().AsSingle();
            Container.BindInterfacesAndSelfTo<SaberDeck.Core.Obs.ObsMonitor>().AsSingle().NonLazy();
            Container.BindInterfacesAndSelfTo<SaberDeck.Platform.WarningHaptics>().AsSingle().NonLazy();
            Container.BindInterfacesAndSelfTo<SaberDeck.Core.StreamerBot.StreamerBotBridge>().AsSingle().NonLazy();
        }
    }
}
