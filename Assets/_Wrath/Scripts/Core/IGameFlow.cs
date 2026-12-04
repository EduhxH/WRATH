namespace Wrath.Core
{
    /// <summary>
    /// O que os menus (WrathMenu) pedem ao "diretor" da cena: pausar, reiniciar, voltar ao título e sair.
    /// O GameDirector (Atos 1-2 e cenas de teste) e o Act3Director (perseguição do Ato 3) implementam.
    /// </summary>
    public interface IGameFlow
    {
        void SetPaused(bool paused);
        void Restart();
        void ReturnToMenu();
        void Quit();
    }
}
