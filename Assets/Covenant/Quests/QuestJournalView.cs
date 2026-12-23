using UnityEngine;
namespace Covenant.Quests {
 public sealed class QuestJournalView:MonoBehaviour {
 [SerializeField] QuestJournal journal;
 [SerializeField] bool visible;
 Vector2 scroll;
 public void Toggle()=>visible=!visible;
 void OnGUI(){if(!visible||journal==null)return;float width=Mathf.Min(480,Screen.width*.48f);GUILayout.BeginArea(new Rect(12,12,width,Screen.height-24),GUI.skin.box);GUILayout.Label("Quest journal");scroll=GUILayout.BeginScrollView(scroll);foreach(var q in journal.Entries()){GUILayout.Label(q.Title+" — "+q.Status);foreach(var line in q.Objectives)GUILayout.Label(line);if(q.Remaining>=0)GUILayout.Label("Time remaining: "+System.TimeSpan.FromSeconds(q.Remaining).ToString());}GUILayout.EndScrollView();if(GUILayout.Button("Close"))visible=false;GUILayout.EndArea();}
 }
 public sealed class QuestViewEntry {public string Id, Giver, Outcome, Reason;public int Completed, Total;public string Title;public QuestStatus Status;public string[] Objectives;public double Remaining;}
}