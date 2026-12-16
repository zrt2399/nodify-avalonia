namespace Nodify.Avalonia.Interactivity
{
    /// <summary>
    /// Provides registration of the default input handler states for <see cref="ItemContainer"/>.
    /// </summary>
    public static partial class ContainerState
    {
        internal static void RegisterDefaultHandlers()
        {
            InputProcessor.Shared<ItemContainer>.RegisterHandlerFactory(e => new Default(e));
        }
    }
}
