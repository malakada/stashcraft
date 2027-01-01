using Dalamud.Game.Command;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace Stashcraft.UI;

/// <summary>Connects the windows to Dalamud's draw loop and the slash command.</summary>
internal sealed class WindowHost : IDisposable
{
    private const string Command = "/stashcraft";

    private readonly IUiBuilder uiBuilder;
    private readonly ICommandManager commands;
    private readonly Window mainWindow;
    private readonly WindowSystem windows = new("Stashcraft");

    public WindowHost(IUiBuilder uiBuilder, ICommandManager commands, Window mainWindow)
    {
        this.uiBuilder = uiBuilder;
        this.commands = commands;
        this.mainWindow = mainWindow;

        windows.AddWindow(mainWindow);
        uiBuilder.Draw += windows.Draw;
        uiBuilder.OpenMainUi += mainWindow.Toggle;
        commands.AddHandler(Command, new CommandInfo((_, _) => mainWindow.Toggle())
        {
            HelpMessage = "Open or close Stashcraft.",
        });
    }

    public void Dispose()
    {
        commands.RemoveHandler(Command);
        uiBuilder.OpenMainUi -= mainWindow.Toggle;
        uiBuilder.Draw -= windows.Draw;
        windows.RemoveAllWindows();
    }
}
