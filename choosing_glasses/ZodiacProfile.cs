namespace choosing_glasses;

public enum ZodiacSign
{
    Aries,
    Taurus,
    Gemini,
    Cancer,
    Leo,
    Virgo,
    Libra,
    Scorpio,
    Sagittarius,
    Capricorn,
    Aquarius,
    Pisces
}

public sealed record ZodiacProfile(
    ZodiacSign Sign,
    string Symbol,
    string Name,
    string Dates,
    string Element,
    string Headline,
    string StyleNote,
    string AccentColor,
    string DeepColor,
    IReadOnlyList<string> PreferredShapes);

public static class ZodiacProfiles
{
    public static IReadOnlyList<ZodiacProfile> All { get; } =
    [
        new(ZodiacSign.Aries, "♈", "Овен", "21.03 — 19.04", "Огонь", "Смелый импульс", "Выбирает заметные линии и оправы с характером.", "#FF8A5B", "#8E264C", ["geometric", "rectangle", "square"]),
        new(ZodiacSign.Taurus, "♉", "Телец", "20.04 — 20.05", "Земля", "Красота в деталях", "Любит тактильные материалы и уверенную классику.", "#8DCD8A", "#176B5A", ["oval", "round", "browline"]),
        new(ZodiacSign.Gemini, "♊", "Близнецы", "21.05 — 20.06", "Воздух", "Игра форм", "Меняет настроение легко — подойдут выразительные силуэты.", "#FFD667", "#BF6B2F", ["geometric", "cat-eye", "rectangle"]),
        new(ZodiacSign.Cancer, "♋", "Рак", "21.06 — 22.07", "Вода", "Мягкое сияние", "Выбирает спокойные формы, которые легко носить каждый день.", "#83C7FF", "#3260A3", ["oval", "round", "rimless"]),
        new(ZodiacSign.Leo, "♌", "Лев", "23.07 — 22.08", "Огонь", "В центре света", "Ему идут акцентные оправы, которые собирают взгляды.", "#FFCF4C", "#C34A24", ["cat-eye", "aviator", "geometric"]),
        new(ZodiacSign.Virgo, "♍", "Дева", "23.08 — 22.09", "Земля", "Чистая точность", "Ценит идеальную посадку, тонкие линии и продуманные детали.", "#B2D780", "#4B7E4B", ["browline", "rectangle", "rimless"]),
        new(ZodiacSign.Libra, "♎", "Весы", "23.09 — 22.10", "Воздух", "Баланс красоты", "Ищет гармонию пропорций и лёгкую выразительность.", "#F7A7D0", "#914F9A", ["oval", "cat-eye", "browline"]),
        new(ZodiacSign.Scorpio, "♏", "Скорпион", "23.10 — 21.11", "Вода", "Магнетичный контур", "Ему подходят графичные формы и глубокие акценты.", "#E76A9A", "#5B1D67", ["geometric", "cat-eye", "square"]),
        new(ZodiacSign.Sagittarius, "♐", "Стрелец", "22.11 — 21.12", "Огонь", "Свободный горизонт", "Любит универсальные оправы, готовые к новым маршрутам.", "#FF9D62", "#A04739", ["aviator", "rectangle", "round"]),
        new(ZodiacSign.Capricorn, "♑", "Козерог", "22.12 — 19.01", "Земля", "Собранный стиль", "Выбирает строгие силуэты, которые работают в любой ситуации.", "#A6B7C8", "#385477", ["rectangle", "browline", "square"]),
        new(ZodiacSign.Aquarius, "♒", "Водолей", "20.01 — 18.02", "Воздух", "Взгляд из будущего", "Тянется к необычным конструкциям и современному дизайну.", "#6FD8E6", "#216D9C", ["geometric", "rimless", "round"]),
        new(ZodiacSign.Pisces, "♓", "Рыбы", "19.02 — 20.03", "Вода", "Мечтательная линия", "Любит плавные формы и деликатную выразительность.", "#A99AF2", "#5B4BA2", ["oval", "round", "cat-eye"])
    ];
}
