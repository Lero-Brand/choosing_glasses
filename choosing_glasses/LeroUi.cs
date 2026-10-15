using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public static class LeroUi
{
    public static readonly Color Wine = Color.FromArgb("#651F2D");
    public static readonly Color WineDark = Color.FromArgb("#43131D");
    public static readonly Color Rose = Color.FromArgb("#B9858D");
    public static readonly Color Paper = Color.FromArgb("#F7F2EA");
    public static readonly Color Ink = Color.FromArgb("#211B1C");
    public static readonly Color Muted = Color.FromArgb("#756A6C");
    public static readonly Color Line = Color.FromArgb("#DED3C9");
    public static readonly Color Success = Color.FromArgb("#416D50");

    public static Border Card(View content, double radius = 28, Color? background = null)
    {
        return new Border
        {
            BackgroundColor = background ?? Colors.White,
            Stroke = Line,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = radius },
            Padding = 18,
            Shadow = new Shadow
            {
                Brush = new SolidColorBrush(Color.FromArgb("#30000000")),
                Opacity = 0.18f,
                Radius = 16,
                Offset = new Point(0, 8)
            },
            Content = content
        };
    }

    public static Button PrimaryButton(string text, EventHandler? clicked = null)
    {
        var button = new Button
        {
            Text = text,
            BackgroundColor = Wine,
            TextColor = Colors.White,
            CornerRadius = 24,
            HeightRequest = 54,
            Padding = new Thickness(22, 0),
            FontAttributes = FontAttributes.Bold,
            FontSize = 16
        };
        if (clicked is not null)
        {
            button.Clicked += clicked;
        }

        return button;
    }

    public static Button SecondaryButton(string text, EventHandler? clicked = null)
    {
        var button = PrimaryButton(text, clicked);
        button.BackgroundColor = Colors.Transparent;
        button.TextColor = Wine;
        button.BorderColor = Wine;
        button.BorderWidth = 1;
        return button;
    }

    public static Label Eyebrow(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        TextColor = Wine,
        CharacterSpacing = 4,
        FontSize = 12,
        FontAttributes = FontAttributes.Bold
    };

    public static Label Title(string text) => new()
    {
        Text = text,
        TextColor = Ink,
        FontSize = 32,
        FontAttributes = FontAttributes.Bold,
        LineBreakMode = LineBreakMode.WordWrap
    };

    public static Label Body(string text) => new()
    {
        Text = text,
        TextColor = Muted,
        FontSize = 16,
        LineHeight = 1.2
    };
}
