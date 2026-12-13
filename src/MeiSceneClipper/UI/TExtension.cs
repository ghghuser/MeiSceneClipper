using System.Windows.Markup;

namespace MeiSceneClipper.UI;

/// <summary>XAMLから文言を参照する拡張。{ui:T キー} の形で使う。</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public string Key { get; set; } = "";

    public TExtension() { }
    public TExtension(string key) => Key = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.Get(Key);
}
