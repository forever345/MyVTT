public interface IActorContextProvider
{
    // Preferowana w³asnoœæ:
    string ActorId { get; }

    // Zapasowo – kompatybilnoœæ z miejscami, gdzie wo³asz metodê:
    string GetActorId();
}
