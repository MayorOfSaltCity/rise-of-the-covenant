using UnityEngine;
namespace Covenant.Core {
 public static class MobileOrientation {
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  static void Apply(){
   if(!Application.isMobilePlatform)return;
   Screen.autorotateToPortrait=false;Screen.autorotateToPortraitUpsideDown=false;
   Screen.autorotateToLandscapeLeft=true;Screen.autorotateToLandscapeRight=true;
   Screen.orientation=ScreenOrientation.AutoRotation;
  }
 }
}