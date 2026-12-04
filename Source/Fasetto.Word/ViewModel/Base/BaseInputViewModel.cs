using Fasetto.Word;
using System;
using System.Threading.Tasks;
using System.Windows.Input;

public abstract class BaseInputViewModel<T> : BaseViewModel
{
    public bool IsSelected { get; set; }
    public string Label { get; set; }

    public T OriginalValue { get; set; }
    public T EditedValue { get; set; }

    public bool Editing { get; set; }
    public bool Working { get; set; }

    public Func<Task<bool>> PrepareAction { get; set; }
    public Func<Task<bool>> CommitAction { get; set; }

    public ICommand EditCommand { get; set; }
    public ICommand CancelCommand { get; set; }
    public ICommand SaveCommand { get; set; }
    public ICommand NullifyCommand { get; set; }

    protected BaseInputViewModel()
    {
        EditCommand = new RelayCommand(async () => await EditAsync());
        CancelCommand = new RelayCommand(async () => await CancelAsync());
        SaveCommand = new RelayCommand(async () => await SaveAsync());
        NullifyCommand = new RelayCommand(async () => await NullifyAsync());
    }

    public virtual async Task EditAsync()
    {
        EditedValue = OriginalValue;
        Editing = true;

        await RunCommandAsync(() => Working, async () =>
        {
            if (PrepareAction != null)
                await PrepareAction();
        });
    }

    public virtual async Task SaveAsync()
    {
        var previousValue = OriginalValue;
        var result = false;

        await RunCommandAsync(() => Working, async () =>
        {
            Editing = false;
            OriginalValue = EditedValue;
            result = CommitAction == null || await CommitAction();
        });

        if (!result)
        {
            OriginalValue = previousValue;
            Editing = true;
        }
        else
        {
            ClearKeyboardFocus();
        }
    }

    public virtual Task CancelAsync()
    {
        EditedValue = OriginalValue;
        Editing = false;
        ClearKeyboardFocus();
        return Task.CompletedTask;
    }

    public virtual Task NullifyAsync()
    {
        Editing = false;
        EditedValue = default;
        OriginalValue = default;
        ClearKeyboardFocus();
        return Task.CompletedTask;
    }

    protected void ClearKeyboardFocus()
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(Keyboard.ClearFocus);
    }
}