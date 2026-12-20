using System.IO;
using IPA;
using IPA.Utilities;
using SaberDeck.Core.Config;
using SaberDeck.Installers;
using SaberDeck.Platform;
using SiraUtil.Zenject;
using IpaLogger = IPA.Logging.Logger;

namespace SaberDeck
{
    [Plugin(RuntimeOptions.SingleStartInit)]
    public sealed class Plugin
    {
        internal const string Version = "0.5.0-beta";

        [Init]
        public Plugin(IpaLogger logger, Zenjector zenjector)
        {
            var log = new IpaLog(logger);
            var dataDir = Path.Combine(UnityGame.UserDataPath, "SaberDeck");

            var config = new ConfigStore(dataDir, log);
            config.Load();
            var secrets = new SecretStore(dataDir, new DpapiProtector(), log);
            secrets.SetActiveProfile(config.Current.Obs.ActiveProfile);
            secrets.Load();

            zenjector.UseLogger(logger);
            zenjector.Install<SaberDeckAppInstaller>(Location.App, config, secrets, log);
            zenjector.Install<SaberDeckMenuInstaller>(Location.Menu);
            zenjector.Install<SaberDeckPlayerInstaller>(Location.StandardPlayer | Location.CampaignPlayer);

            log.Info("SaberDeck " + Version + " initialised (game " + UnityGame.GameVersion + "). OBS host " +
                     config.Current.Obs.Host + ":" + config.Current.Obs.Port + ", auto connect " + config.Current.Obs.AutoConnect + ".");
        }

        [OnStart]
        public void OnApplicationStart() { }

        [OnExit]
        public void OnApplicationQuit() { }
    }
}
