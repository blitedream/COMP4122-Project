using System;
using System.Collections;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        IEnumerator CheckBinFixture()
        {
            // Invoked only by the standalone arena playtest flag.
            while(!bound)yield return null;
            var rules=session.Rules;
            const int carrier=0,victim=1;
            var held=rules.CompleteKnifeTurn(carrier,1,new int[0]); // use normal cut accounting
            for(int turn=2;held.Count==0 && turn<=session.settings.hitsToDrop+2;turn++)
                held=rules.CompleteKnifeTurn(carrier,turn,new[]{victim});
            Vector3 approach=bins[0].home+Vector3.back;
            Debug.Log("[PVP] BIN SITE base="+bins[0].home+" plate="+tableCenter+" spawn="+spawn[0]);
            if(held.Count!=1 || !rules.Pickup(carrier,held[0])){ArenaFail("create held food");yield break;}
            motors[carrier].Respawn(approach);
            Interact(carrier);
            if(rules.Foods.ContainsKey(held[0])){ArenaFail("discard food with E");yield break;}
            rules.DashContact(carrier,victim,1,Time.timeAsDouble);
            if(!rules.LiftPlayer(carrier,victim,Time.timeAsDouble)){ArenaFail("lift stunned opponent");yield break;}
            var f=new InputFrame{sequence=inputs[carrier].sequence+1,drop=true};
            Accept(carrier,f);
            double deadline=rules.Players[victim].respawnAt;
            if(deadline<=Time.timeAsDouble+4.99){ArenaFail("Q disposal and authoritative deadline");yield break;}
            while(Time.timeAsDouble<deadline)
            {
                if(rules.Players[victim].respawnAt==0){ArenaFail("early spawn");yield break;}
                yield return null;
            }
            yield return null;
            if(rules.Players[victim].respawnAt!=0 || respawns[victim]<1 ||
                Vector3.Distance(motors[victim].transform.position,spawn[victim])>1f)
            {ArenaFail("spawn on plate");yield break;}
            Debug.Log("[PVP] ARENA SMOKE PASS");Application.Quit(0);
        }
        static void ArenaFail(string reason){Debug.LogError("[PVP] ARENA SMOKE FAIL "+reason);Application.Quit(3);}
    }
}
