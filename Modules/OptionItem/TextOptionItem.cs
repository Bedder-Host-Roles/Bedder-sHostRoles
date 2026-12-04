using System.Text.Json;

namespace BHR;

public class TextOptionItem : OptionItem
{
    // 必須情報
    public IntegerValueRule Rule {get; set;}

    // コンストラクタ
    public TextOptionItem(int id, string name, int defaultValue, TabGroup tab, bool isSingleValue, bool vanilla)
    : base(id, name, defaultValue, tab, isSingleValue, vanillaStr: vanilla)
    {
        IsText = true;
        IsHeader = true;
    }
    public static TextOptionItem Create(
        int id, string name, TabGroup tab, bool isSingleValue = false, bool vanillaText = false
    )
    {
        return new TextOptionItem(
            id, name, 0, tab, isSingleValue, vanillaText
        );
    }

    public override string GetString()
    {
        return Translator.GetString(Name);
    }

    public override void SetValue(object afterValue, bool doSync = true)
    {
        // Const value, do nothing for TextOptionItem
    }
    
    public override object ParseJson(JsonElement json)
    {
        return null;
    }
}
