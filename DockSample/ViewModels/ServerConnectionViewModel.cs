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
            ConnectCommand.NotifyCanExecuteChanged();
            DisconnectCommand.NotifyCanExecuteChanged();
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

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        try
        {
            await _connection.ConnectAsync(_settings.Current.General.ServerUrl);
        }
        catch (ServerConnectionException e)
        {
            _dialogs.ShowError(e.Message);
        }
    }

    private bool CanConnect() => _connection.State == ServerConnectionState.Disconnected;

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private Task DisconnectAsync() => _connection.DisconnectAsync();

    // 接続の途中は切断できない（申し込みの返事を待っている間に閉じると、サーバー側に接続が残ることがあるため）
    private bool CanDisconnect() => _connection.State is ServerConnectionState.Connected or ServerConnectionState.Reconnecting;
}
