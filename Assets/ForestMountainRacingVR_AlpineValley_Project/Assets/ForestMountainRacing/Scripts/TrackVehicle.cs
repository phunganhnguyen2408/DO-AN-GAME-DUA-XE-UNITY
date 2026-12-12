using UnityEngine;
namespace ForestMountainRacing {
 public class TrackVehicle : MonoBehaviour {
  public Transform[] waypoints; public float speed=13f,turnSpeed=5f; int index;
  void Update(){
   if(waypoints==null||waypoints.Length==0)return;
   Vector3 target=waypoints[index].position; target.y=transform.position.y;
   Vector3 d=target-transform.position;
   if(d.sqrMagnitude<1.2f){index=(index+1)%waypoints.Length;return;}
   Vector3 dir=d.normalized; transform.position+=dir*speed*Time.deltaTime;
   if(dir.sqrMagnitude>.001f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(dir),turnSpeed*Time.deltaTime);
  }
 }
}
