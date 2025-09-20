using UnityEngine;

[CreateAssetMenu(fileName = "ClientCredentials", menuName = "Settings/Client Credentials")]
public class ClientCredentialsSO : ScriptableObject
{
    [Header("Client Credentials")]
    public string ClientID;
    public string ClientSecret;
}