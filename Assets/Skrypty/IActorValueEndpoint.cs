using System;

public interface IActorValueEndpoint
{
    string ActorId { get; }
    event Action<IActorValueEndpoint, string, string, ValueOrigin> OnValueChanged;
    bool CanAccept(string key);
    string ReadValue(string key);
    void WriteValue(string key, string value, ValueOrigin origin); // mo¿e zostaæ niewykorzystywane przez mostek
    string GetValue(string key); // aliasy dla starszych endpointów
    void SetValue(string key, string value);
}
