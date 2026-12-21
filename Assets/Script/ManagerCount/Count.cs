using UnityEngine;
using System.Collections;
using UnityEngine.UI;

public class Count : MonoBehaviour {

    public Text Level;
    private static Count current;
    private bool played;
	void Awake () {

        if (PlayerPrefs.HasKey("intro") == false)
        {
            PlayerPrefs.SetFloat("intro", 0);
            PlayerPrefs.Save();
        }

            Level.text = TreadShred.Progression.Campaign.HudLabel(TreadShredProgress.Ensure().CurrentNumber());
            Time.timeScale = 0;
            current = this;
       
	}

    public static bool Replay()
    {
        if (current == null)
            return false;
        Time.timeScale = 0;
        TreadShredWeaponToggle.SetVisible(false);
        current.gameObject.SetActive(true);
        var animator = current.GetComponent<Animator>();
        animator.enabled = true;
        animator.Rebind();
        animator.Update(0f);
        return true;
    }

    public void Letstart()
    {
        Time.timeScale = 1;
        if (!played)
            MusicManager.instance.InGameTank();
        played = true;
        TreadShredWeaponToggle.SetVisible(true);
        gameObject.SetActive(false);
    }

    public void CountThree()
    {
        MusicManager.instance.Three();
    }

    public void CountTwo()
    {
        MusicManager.instance.Two();
    }

    public void CountOne()
    {
        MusicManager.instance.One();
    }
}
