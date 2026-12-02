using System.Collections;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        bool ovenProbeActive;
        Vector3 ovenProbeDirection;

        void ApplyOvenProbeInput(InputFrame input)
        {
            var cameraYaw=Quaternion.Euler(0,motors[local].ViewYaw,0);
            var relative=Quaternion.Inverse(cameraYaw)*ovenProbeDirection;
            input.move=new Vector2(relative.x,relative.z);
        }

        IEnumerator CheckOvenCollision()
        {
            while(!bound) yield return null;
            if(ovenSolid==null || ovenDoor==null){OvenProbeFail("Missing fixture");yield break;}
            int slot=local;
            var actor=motors[slot];
            var rules=session.Rules;
            System.Array.Clear(session.State.bots,0,4);
            int firstRespawn=respawns[slot];
            // Exercise the case of a replicated/thrown actor already embedded near the back wall.
            actor.Respawn(ovenSolid.bounds.center - ovenFront*.9f);
            yield return null;
            if(respawns[slot]!=firstRespawn+1 || Vector3.Dot(actor.transform.position-ovenMouth,ovenFront)<=0 ||
               OvenDistance(slot)>StationLimit(0))
            {OvenProbeFail("Embedded actor did not recover on the walkable service side");yield break;}

            int foodId=-1;
            for(int turn=1;turn<=session.settings.hitsToDrop;turn++)
            {
                var ids=rules.CompleteKnifeTurn(1,turn,new[]{0});
                if(ids.Count>0) foodId=ids[0];
            }
            if(foodId<0 || !rules.Pickup(slot,foodId)){OvenProbeFail("Cannot load test bun");yield break;}
            Interact(slot);
            if(rules.Stations[0].food!=foodId){OvenProbeFail("Cannot operate oven from aisle");yield break;}
            rules.Foods[foodId].readyAt=Time.timeAsDouble+1.3;
            ovenProbeActive=true;
            ovenProbeDirection=-ovenFront;
            actor.Knock(-ovenFront);
            float stop=Time.time+2.4f;
            bool sawClosed=false;
            while(Time.time<stop)
            {
                sawClosed|=ovenDoor.Amount<.05f;
                if(Vector3.Dot(actor.transform.position-ovenMouth,ovenFront)<-.03f ||
                   respawns[slot]!=firstRespawn+1)
                {OvenProbeFail("Pushed through cabinet during door animation");yield break;}
                yield return null;
            }
            if(!sawClosed || ovenDoor.Amount<.95f){OvenProbeFail("Door did not close and reopen");yield break;}
            var start=actor.transform.position;
            ovenProbeDirection=ovenFront;
            yield return new WaitForSeconds(.5f);
            if(Vector3.Dot(actor.transform.position-start,ovenFront)<.5f)
            {OvenProbeFail("Actor could not walk back into the aisle: "+start+" -> "+actor.transform.position);yield break;}
            Debug.Log("[PVP] OVEN COLLISION PASS recovery, animation, knockback and walk-away");
            Application.Quit(0);
        }

        static void OvenProbeFail(string reason)
        {
            Debug.LogError("[PVP] OVEN COLLISION FAIL "+reason);
            Application.Quit(5);
        }
    }
}
