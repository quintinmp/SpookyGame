// One place to ask "is any menu up?" for HUD visibility
public static class MenuState
{
    public static bool AnyOpen
    {
        get
        {
            if (SaveMenu.Instance != null && SaveMenu.Instance.IsOpen) return true;
            if (PauseMenu.Instance != null && PauseMenu.Instance.IsOpen) return true;

            BootstrapLoader loader = BootstrapLoader.Instance;
            return loader != null && loader.IsInMainMenu;
        }
    }
}