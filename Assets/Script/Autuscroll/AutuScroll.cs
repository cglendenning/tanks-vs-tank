using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class AutuScroll : MonoBehaviour
{
    private static readonly WaitForSeconds InitialWait = new WaitForSeconds(0.5f);
    private static readonly WaitForSeconds StepWait = new WaitForSeconds(0.03f);

    public static AutuScroll instance;
    public ScrollRect myScrollRect;
    public Scrollbar newScrollBar;
    public bool ismove;

    public void Start()
    {
        instance = this;
        myScrollRect.verticalNormalizedPosition = 1f;
        StartCoroutine(Delay());
    }

    IEnumerator Delay()
    {
        yield return InitialWait;
        var target = Memory.instance.SelectedScrollPosition(myScrollRect);
        while (ismove == false && Mathf.Abs(myScrollRect.verticalNormalizedPosition - target) > 0.001f)
        {
            yield return StepWait;
            if (ismove == false)
                myScrollRect.verticalNormalizedPosition = Mathf.MoveTowards(myScrollRect.verticalNormalizedPosition, target, 0.02f);
        }
    }
}
