namespace Pulse.UI

open System.ComponentModel

/// The smallest INotifyPropertyChanged base that keeps the compiled-binding
/// path free of reflection: the generated property descriptor calls the
/// typed getter directly, and the binding engine listens by property name.
[<AbstractClass>]
type ObservableObject() =
    let changed = Event<PropertyChangedEventHandler, PropertyChangedEventArgs>()

    [<CLIEvent>]
    member _.PropertyChanged = changed.Publish

    member this.OnPropertyChanged(name: string) =
        changed.Trigger(this, PropertyChangedEventArgs name)

    interface INotifyPropertyChanged with
        [<CLIEvent>]
        member this.PropertyChanged = changed.Publish
