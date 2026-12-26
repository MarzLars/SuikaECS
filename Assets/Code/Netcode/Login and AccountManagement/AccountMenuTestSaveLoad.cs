using UnityEngine;

namespace Suika.Scripts.Login_and_AccountManagement
{
    /// <summary>
    /// Legacy inspector hook kept for account-management scene wiring.
    /// </summary>
    public sealed class AccountMenuTestSaveLoad : MonoBehaviour
    {
        public void Initialize(AccountManagementView view)
        {
            _ = view;
        }
    }
}