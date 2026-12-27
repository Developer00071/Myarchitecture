using MyArchitecture.Domain.Briefs;

namespace MyArchitecture.Domain.Design;

public sealed record Palette(
    string Facade, string FacadeAccent, string Roof, string Frame,
    string Wall, string AccentWall, string Floor, string Tile,
    string Furniture, string Fabric, string Accent, string Metal);

/// <summary>Дизайн-концепция: палитра и материалы, которыми пользуются и смета, и 3D-модель.</summary>
public sealed record DesignConcept(DesignStyle Style, string Name, string Description, string FacadeTexture, Palette Palette)
{
    public static DesignConcept For(DesignStyle style, WallMaterial material)
    {
        var concept = Base(style);
        return material switch
        {
            WallMaterial.Wood => concept with { FacadeTexture = "wood", Palette = concept.Palette with { Facade = "#B98A5E" } },
            WallMaterial.Brick when style is not (DesignStyle.Minimalism or DesignStyle.Eastern) =>
                concept with { FacadeTexture = "brick", Palette = concept.Palette with { Facade = style == DesignStyle.Classic ? "#C9A27C" : "#A65F48" } },
            _ => concept
        };
    }

    private static DesignConcept Base(DesignStyle style) => style switch
    {
        DesignStyle.Minimalism => new(style, "Минимализм",
            "Белые плоскости, скрытое хранение, большие окна. Цвет дают только дерево и зелень за стеклом.", "plaster",
            new("#F3F4F2", "#D5D8D6", "#5B6264", "#3A4144", "#F6F6F4", "#DDE2E1", "#CDB595", "#D9DCDB", "#E9E7E2", "#A9B2B3", "#5F7F78", "#8C9395")),
        DesignStyle.Classic => new(style, "Классика",
            "Светлый фасад с карнизом, скатная крыша, тёплый паркет и глубокие зелёные акценты.", "plaster",
            new("#EFE6D2", "#FFFFFF", "#7A3F33", "#FFFFFF", "#F2EBDD", "#7C9082", "#9A6B43", "#E8E0D0", "#6E4A32", "#3F5E52", "#B08D4C", "#B08D4C")),
        DesignStyle.Scandinavian => new(style, "Скандинавский",
            "Светлые стены, берёза и сосна, серо-голубой текстиль. Много дневного света и мягких тканей.", "plaster",
            new("#E4E8E6", "#C79F6F", "#3F474A", "#FFFFFF", "#F7F7F3", "#B7CBD3", "#DCC19A", "#DFE5E6", "#E3C9A0", "#7C98A6", "#E0B04C", "#4A5052")),
        DesignStyle.Loft => new(style, "Лофт",
            "Кирпич и бетон, чёрный металл, кожа и тёмное дерево. Окна с тонкими чёрными рамами.", "brick",
            new("#A65F48", "#4A4F52", "#2F3437", "#1F2426", "#D8D4CD", "#A4573F", "#7D5A3E", "#8C8F8E", "#5A4334", "#8A5A3B", "#D08B36", "#24292B")),
        DesignStyle.Eastern => new(style, "Восточный",
            "Песочный фасад, резное дерево, бирюза и гранат. Просторная гостиная для большой семьи и гостей.", "plaster",
            new("#E8D3A8", "#1F8A8C", "#8C5A3A", "#6B4226", "#F4E9D3", "#2C9396", "#A9723F", "#CFE3DF", "#7A4A2A", "#A32E3B", "#E3A62F", "#C09543")),
        _ => new(style, "Современный",
            "Чистые объёмы, панорамное остекление, тёплое дерево рядом с графитом.", "plaster",
            new("#ECEDEA", "#A9764A", "#3E484C", "#2B3336", "#F3F2EE", "#4F6B73", "#B98E62", "#C9CFD0", "#9C7450", "#5C7681", "#E2A93B", "#3A4246"))
    };
}
