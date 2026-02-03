// ValueOrigin.cs
public enum ValueOrigin
{
    Unknown = 0,
    Overlay = 1,
    DTO = 2,
    Runtime = 3,
    Import = 4,
    Editor = 5,
    Bridge = 6,   // zmiana rozg³oszona przez mostek
}
