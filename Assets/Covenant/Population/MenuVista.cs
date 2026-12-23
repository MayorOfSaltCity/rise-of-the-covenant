using UnityEngine;
using Covenant.Core;
public sealed class MenuVista:MonoBehaviour {
 [SerializeField] Transform hillside,volcano;
 [SerializeField] GameObject[] equippedPresentation;
 [SerializeField] ParticleSystem smoke,clouds,ash,embers;
 [SerializeField] Light craterGlow,lightning;
 [SerializeField] float glowIntensity=3;
 Camera view;Vector3 previousPosition;Quaternion previousRotation;bool presenting;
 float nextFlash,flashUntil;
 void LateUpdate(){var life=GameLifecycle.Instance;bool show=life!=null&&life.Modes.Current==GameMode.MainMenu;
 if(show&&!presenting)Begin();else if(!show&&presenting)End();
 if(!presenting)return;float t=Time.unscaledTime;
 if(craterGlow!=null)craterGlow.intensity=glowIntensity*(.85f+.15f*Mathf.Sin(t*1.7f)+.08f*Mathf.Sin(t*4.3f));
 if(lightning!=null){if(t>=nextFlash){flashUntil=t+.15f;nextFlash=t+8+Mathf.PerlinNoise(t,2)*12;}lightning.enabled=t<flashUntil;}}
 void Begin(){view=Camera.main;if(view==null||hillside==null||volcano==null)return;presenting=true;previousPosition=view.transform.position;previousRotation=view.transform.rotation;
 var direction=Vector3.ProjectOnPlane(volcano.position-hillside.position,Vector3.up).normalized;if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
 var right=Vector3.Cross(Vector3.up,direction);view.transform.position=hillside.position-direction*5+right*2+Vector3.up*2.2f;view.transform.LookAt(Vector3.Lerp(hillside.position+Vector3.up*1.5f,volcano.position,.08f));
 foreach(var item in equippedPresentation??System.Array.Empty<GameObject>())if(item!=null)item.SetActive(true);
 foreach(var p in new[]{smoke,clouds,ash,embers})if(p!=null){var main=p.main;main.useUnscaledTime=true;p.Play(true);}
 if(craterGlow!=null)craterGlow.enabled=true;nextFlash=Time.unscaledTime+8;}
 void End(){presenting=false;if(view!=null)view.transform.SetPositionAndRotation(previousPosition,previousRotation);foreach(var item in equippedPresentation??System.Array.Empty<GameObject>())if(item!=null)item.SetActive(false);foreach(var p in new[]{smoke,clouds,ash,embers})if(p!=null){var main=p.main;main.useUnscaledTime=false;}if(lightning!=null)lightning.enabled=false;}
 void OnDisable(){if(presenting)End();}
}