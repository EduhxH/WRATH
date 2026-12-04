namespace Wrath.Core
{
    /// <summary>
    /// O que os menus (WrathMenu) pedem ao "diretor" da cena: começar, pausar, reiniciar, voltar ao menu e sair.
    /// O GameDirector (arena do Círculo I) e o Act3Director (perseguição do Ato 3) implementam.
    /// </summary>
    public interface IGameFlow
    {
        void StartRun();
        void SetPaused(bool paused);
        void Restart();
        void ReturnToMenu();
        void Quit();
    }
}
