using UnityEngine;
using UnityEngine.UIElements;
using Covenant.Persistence;
using Covenant.Core;
namespace Covenant.UI {
 [RequireComponent(typeof(UIDocument))]
 public sealed class SaveMenuDocument:MonoBehaviour {
 [SerializeField] WorldSaveService service;[SerializeField] WorldLoadCoordinator loader;
 Button save,load,cont;TextField slot;Label status;
 void OnEnable(){var root=GetComponent<UIDocument>().rootVisualElement;save=root.Q<Button>("save-game");load=root.Q<Button>("load-game");cont=root.Q<Button>("continue-game");slot=root.Q<TextField>("save-slot");status=root.Q<Label>("save-status");if(save!=null)save.clicked+=Save;if(load!=null)load.clicked+=Load;if(cont!=null)cont.clicked+=Continue;}
 void OnDisable(){if(save!=null)save.clicked-=Save;if(load!=null)load.clicked-=Load;if(cont!=null)cont.clicked-=Continue;}
 string Slot=>slot==null?"manual":slot.value;
 void Save(){if(service==null||GameLifecycle.Instance==null||GameLifecycle.Instance.Modes.Current!=GameMode.Pause)return;bool ok=service.Save(Slot);if(status!=null)status.text=ok?"Saved":service.Error;}
 void Load(){if(loader!=null)loader.Begin(Slot);}
 void Continue(){if(loader!=null)loader.Begin("autosave");}
 void Update(){if(loader!=null&&status!=null&&loader.Error!=null)status.text=loader.Error;}
 }
}