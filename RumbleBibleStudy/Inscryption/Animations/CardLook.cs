using System.Linq;

namespace RumbleBibleStudy.Inscryption;

/// <summary>A snapshot of everything a card face shows. Taken when a change is queued, drawn when it plays.</summary>
public sealed class CardLook
{
    public CardDefinitions Def;
    public int Health, MaxHealth, Power;
    public Sigil[] Sigils;
    public CardBackType Back;

    public static CardLook Of(CardInstance card) => new()
    {
        Def = card.Definitions,
        Health = card.Health,
        MaxHealth = card.MaxHealth,
        Power = card.GetPower(),
        Sigils = card.Sigils.ToArray(),
        Back = card.BackType
    };

    public bool FaceDiffers(CardLook o) =>
        Def != o.Def || Health != o.Health || MaxHealth != o.MaxHealth || Power != o.Power ||
        !Sigils.SequenceEqual(o.Sigils);

    public bool Differs(CardLook o) => FaceDiffers(o) || Back != o.Back;
}