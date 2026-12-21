using UnityEngine;
using UnityEngine.SceneManagement;

public class TreadShredBaseConfirmation : MonoBehaviour
{
    public GameObject dialogRoot;

    private void Awake()
    {
        if (dialogRoot != null)
            dialogRoot.SetActive(false);
    }

    public void RequestReturnToBase()
    {
        if (dialogRoot != null)
            dialogRoot.SetActive(true);
    }

    public void CancelReturnToBase()
    {
        if (dialogRoot != null)
            dialogRoot.SetActive(false);
    }

    public void ConfirmReturnToBase()
    {
        if (dialogRoot != null)
            dialogRoot.SetActive(false);

        var managerButton = FindFirstObjectByType<ManagerButton>();
        if (managerButton != null)
        {
            managerButton.LoadMenu();
            return;
        }

        if (LoadLv.instance != null)
        {
            LoadLv.instance.PlayToMenu();
            return;
        }

        SceneManager.LoadScene("Start");
    }
}
