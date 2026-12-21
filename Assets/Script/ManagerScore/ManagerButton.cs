using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


public class ManagerButton : MonoBehaviour {


    public GameObject BgIg;
    public GameObject KillScore;
    public GameObject Heart;
    public GameObject Styte;
    public GameObject PauseGameObj;

    public GameObject CountObj;
  
    
    public void NextLv()
    {
        if (TreadShredNextMissionOffer.ShowBeforeNext(TreadShredUi.FindFont(GameObject.Find("Canvas")), LoadNextMission))
            return;
        LoadNextMission();
    }

    private void LoadNextMission() => TreadShredCampaign.Next();

    public void Retry()
    {
        string level = SceneManager.GetActiveScene().name;
        ManagerScore.BeginNewRun();
        SceneManager.LoadScene(level);
    }

    public void LoadMenu()
    {
        ManagerScore.EndRun();
        Time.timeScale = 1;
        SceneManager.LoadScene("Start");
    }

    public void PauseGame()
    {
        if (!PauseGameObj.activeInHierarchy)
        {
            CountObj.GetComponent<Animator>().enabled = false;
          
            Styte.SetActive(false);
            BgIg.SetActive(false);
            KillScore.SetActive(false);
            Heart.SetActive(false);
            PauseGameObj.SetActive(true);
            TreadShredOverdriveBadge.SetVisible(false);
            TreadShredWeaponToggle.SetVisible(false);
            TreadShredMissionLabel.SetVisible(false);
            Time.timeScale = 0;
        }
        else
        {
            PauseGameObj.SetActive(false);
            TreadShredOverdriveBadge.SetVisible(true);
            TreadShredMissionLabel.SetVisible(true);
            if (!Count.Replay())
            {
                Debug.LogWarning("[Pause] no countdown in this scene; play resumes at once");
                Time.timeScale = 1;
                TreadShredWeaponToggle.SetVisible(true);
            }
            BgIg.SetActive(true);
            KillScore.SetActive(true);
            Heart.SetActive(true);
            Styte.SetActive(true);
        }
    }

}
