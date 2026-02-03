public interface IInitiativeWritable
{
    void SetInitiative(string actorId, int initiative, bool refreshSinks = true);
}