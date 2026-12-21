using UnityEngine;
using UnityEngine.UIElements;
using Covenant.Core;
namespace Covenant.Combat {
 [RequireComponent(typeof(UIDocument))]
 public sealed class CombatTouch:MonoBehaviour {
 [SerializeField] AttackController attacks;
 [SerializeField] Combatant actor;
 [SerializeField] float defenceDuration=.5f,defenceCost=5;
 VisualElement root;
 bool Allowed=>GameLifecycle.Instance!=null&&GameLifecycle.Instance.Modes.AcceptsMovement;
 void Update(){var next=GetComponent<UIDocument>().rootVisualElement;if(next==root)return;Unbind();root=next;Bind("light-attack",Light);Bind("heavy-attack",Heavy);Bind("block",Block);Bind("parry",Parry);Bind("dodge",Dodge);}
 void Light(){if(Allowed)attacks?.Light();}void Heavy(){if(Allowed)attacks?.Heavy();}
 void Block(){if(Allowed)actor?.Defend(Defence.Block,defenceDuration,defenceCost);}
 void Parry(){if(Allowed)actor?.Defend(Defence.Parry,defenceDuration,defenceCost);}
 void Dodge(){if(Allowed)actor?.Defend(Defence.Dodge,defenceDuration,defenceCost);}
 void Bind(string id,System.Action action){var button=root?.Q<Button>(id);if(button!=null)button.clicked+=action;}
 void Remove(string id,System.Action action){var button=root?.Q<Button>(id);if(button!=null)button.clicked-=action;}
 void Unbind(){Remove("light-attack",Light);Remove("heavy-attack",Heavy);Remove("block",Block);Remove("parry",Parry);Remove("dodge",Dodge);}
 void OnDisable(){Unbind();root=null;}
 }
}