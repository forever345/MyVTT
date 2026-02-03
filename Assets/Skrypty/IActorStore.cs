using System;

public interface IActorStore
{
    ActorDTO Find(string actorName);
    void Touch(string actorName, Action<ActorDTO> mutator);
    void SaveSession();
}
