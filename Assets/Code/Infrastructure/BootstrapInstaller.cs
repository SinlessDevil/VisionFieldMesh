using Code.Cameras.Provider;
using Code.Enemies.Factory;
using Code.Enemies.Provider;
using Code.Infrastructure.Factory;
using Code.Levels;
using Code.Players.Factory;
using Code.Players.Provider;
using Code.VisionCone.Factory;
using UnityEngine.SceneManagement;
using Zenject;

namespace Code.Infrastructure
{
    public class BootstrapInstaller : MonoInstaller, IInitializable
    {
        private const string SceneName = "Game";
        
        public override void InstallBindings()
        {
            Container.BindInterfacesTo<BootstrapInstaller>().FromInstance(this).AsSingle();

            BindFactory();
            BindProvider();
            BindLevelController();
        }

        private void BindFactory()
        {
            Container.BindInterfacesTo<PlayerFactory>().AsSingle();
            Container.BindInterfacesTo<EnemyFactory>().AsSingle();
            Container.BindInterfacesTo<VisionConeFactory>().AsSingle();
            
            Container.BindInterfacesTo<UIFactory>().AsSingle();
        }
        
        private void BindProvider()
        {
            Container.Bind<ICameraProvider>().To<CameraProvider>().AsSingle();
            Container.Bind<IPlayerProvider>().To<PlayerProvider>().AsSingle();
            Container.Bind<IEnemyProvider>().To<EnemyProvider>().AsSingle();
        }
        
        private void BindLevelController()
        {
            Container.Bind<ILevelController>().To<LevelController>().AsSingle();
        }
        
        public void Initialize() => SceneManager.LoadScene(SceneName);
    }
}