using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DockSample.Services;

namespace DockSample.ViewModels;

/// <summary>上部のボタンの列の、サーバーへの接続・切断と、つながっているかの表示</summary>
public partial class ServerConnectionViewModel : ObservableObject
{
    private readonly IServerConnectionService _connection;
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogs;

    public ServerConnectionViewModel(IServerConnectionService connection, ISettingsService settings, IDialogService dialogs)
    {
        _connection = connection;
        _settings = settings;
        _dialogs = dialogs;
        _connection.StateChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(State));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(ToggleToolTip));
            ToggleCommand.NotifyCanExecuteChanged();
        };
    }

    public ServerConnectionState State => _connection.State;

    public string StatusText => _connection.State switch
    {
        ServerConnectionState.Connecting => "Connecting...",
        ServerConnectionState.Connected => $"Connected: {_connection.ServerName}",
        ServerConnectionState.Reconnecting => "Reconnecting...",
        _ => "Disconnected",
    };

    public string ToggleToolTip => _connection.State == ServerConnectionState.Disconnected
        ? "Click to connect"
        : "Click to disconnect";

    /// <summary>状態の表示をクリックしたとき：切断していれば接続、つながっていれば（つなぎ直しの途中も）切断</summary>
    [RelayCommand(CanExecute = nameof(CanToggle))]
    private async Task ToggleAsync()
    {
        if (_connection.State != ServerConnectionState.Disconnected)
        {
            await _connection.DisconnectAsync();
            return;
        }

        try
        {
            await _connection.ConnectAsync(_settings.Current.General.ServerUrl);
        }
        catch (ServerConnectionException e)
        {
            _dialogs.ShowError(e.Message);
        }
    }

    // 接続の途中は押せない（申し込みの返事を待っている間に切断すると、サーバー側に接続が残ることがあるため）
    private bool CanToggle() => _connection.State != ServerConnectionState.Connecting;
}
