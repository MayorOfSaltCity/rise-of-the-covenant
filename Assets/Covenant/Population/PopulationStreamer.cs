using System.Collections;
using UnityEngine;

/// <summary>Keeps only the inhabitants near the camera active, building a few at a time.</summary>
public sealed class PopulationStreamer : MonoBehaviour
{
    [SerializeField, Min(10)] float radius = 70;
    [SerializeField, Min(1)] int maxActive = 30;
    [SerializeField, Min(1)] int buildsPerTick = 2;
    PopulationMember[] members;

    void Awake()
    {
        members = GetComponentsInChildren<PopulationMember>(true);
        foreach (var member in members) member.gameObject.SetActive(false);
    }

    IEnumerator Start()
    {
        var wait = new WaitForSeconds(.25f);
        while (true)
        {
            var view = Camera.main;
            if (view != null) Refresh(view.transform.position);
            yield return wait;
        }
    }

    void Refresh(Vector3 centre)
    {
        int active = 0, built = 0;
        foreach (var member in members)
        {
            if (!member.gameObject.activeSelf) continue;
            if ((member.transform.position - centre).sqrMagnitude > (radius + 15) * (radius + 15)) member.gameObject.SetActive(false);
            else active++;
        }
        foreach (var member in members)
        {
            if (built >= buildsPerTick || active >= maxActive) break;
            if (member.gameObject.activeSelf || (member.transform.position - centre).sqrMagnitude > radius * radius) continue;
            member.gameObject.SetActive(true);
            active++;
            built++;
        }
    }
}
