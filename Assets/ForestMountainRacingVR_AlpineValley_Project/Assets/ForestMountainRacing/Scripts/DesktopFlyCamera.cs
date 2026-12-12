using UnityEngine;
namespace ForestMountainRacing {
 public class DesktopFlyCamera : MonoBehaviour {
  public float moveSpeed=18f, lookSensitivity=2f; float pitch,yaw;
  void Start(){ var e=transform.eulerAngles; pitch=e.x; yaw=e.y; }
  void Update(){
   if(Input.GetMouseButton(1)){ yaw+=Input.GetAxis("Mouse X")*lookSensitivity; pitch-=Input.GetAxis("Mouse Y")*lookSensitivity; pitch=Mathf.Clamp(pitch,-85,85); transform.rotation=Quaternion.Euler(pitch,yaw,0); }
   float s=moveSpeed*(Input.GetKey(KeyCode.LeftShift)?2:1);
   Vector3 m=transform.right*Input.GetAxisRaw("Horizontal")+transform.forward*Input.GetAxisRaw("Vertical");
   if(Input.GetKey(KeyCode.E))m+=Vector3.up; if(Input.GetKey(KeyCode.Q))m+=Vector3.down;
   transform.position+=m*s*Time.deltaTime;
  }
 }
}
