namespace Pulse.Theme

/// F# has no module initializer. The generated dictionary registers itself
/// from this explicit call, before the app creates its first Window.
type internal Marker = class end

module Registration =
    let register () =
        LibreWPF.Xaml.Generated.XsgSupport.registerComponents(typeof<Marker>.Assembly)
