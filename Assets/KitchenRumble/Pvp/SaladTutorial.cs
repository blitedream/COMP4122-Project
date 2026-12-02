using UnityEngine;
using UnityEngine.InputSystem;

namespace KitchenRumble.Pvp
{
    public enum SaladIngredient { Lettuce, Tomato }
    public enum SaladLocation { Hidden, Ground, Hand, BoardWhole, BoardCut, Bowl }

    public sealed class SaladTutorial : MonoBehaviour
    {
        enum Step { Move, Jump, Dash, LiftCoach, TossCoach, SelectWeapon, Inspect, ThrowWeapon, Harvest,
            Pickup, TossFood, Reclaim, Board, Cut, LiftFood, Serve, Donate, TomatoPickup, TomatoBoard,
            TomatoCut, TomatoLift, TomatoServe, Fire, Finished }

        const int CutsRequired = 3;
        PvpSession session;
        SaladTutorialWorld world;
        TutorialPanFire drill;
        Step step;
        SaladIngredient ingredient;
        Step resumeAfterPickup;
        bool reclaiming, holding, bladeContact, coachContact;
        float walked, looked;
        Vector3 lastPosition;
        long jumpAtEntry, dashAtEntry;
        int inspectionsAtEntry, throwsAtEntry;
        public int Chops { get; private set; }
        public bool LettuceServed { get; private set; }
        public bool TomatoServed { get; private set; }
        public bool Complete => step == Step.Finished;
        public bool Paused => session == null || session.MatchMenuOpen;
        public int StepCount => (int)Step.Fire + 4;
        public int StepNumber => Complete ? StepCount : 1 + (int)step + (step==Step.Fire?drill.StageIndex:0);
        public string Chapter => step<=Step.TossCoach?"Movement":step<=Step.Harvest?"Weapons":step<Step.Fire?"Kitchen": "Grease fire";
        public Transform Target => reclaiming ? world.LooseFood : step switch
        {
            Step.Dash or Step.LiftCoach or Step.Harvest or Step.Donate => world.Coach,
            Step.Pickup or Step.Reclaim or Step.TomatoPickup => world.LooseFood,
            Step.Board or Step.Cut or Step.LiftFood or Step.TomatoBoard or Step.TomatoCut or Step.TomatoLift => world.Board,
            Step.Serve or Step.TomatoServe => world.Bowl,
            Step.Fire => drill.Target,
            _ => null
        };
        public string Instruction => reclaiming?"Recover your ingredient":step switch {
            Step.Move => "Move and look around", Step.Jump => "Jump", Step.Dash => "Dash into Coach Lettuce",
            Step.LiftCoach => "Lift the stunned coach", Step.TossCoach => "Throw the coach", Step.SelectWeapon => "Switch weapons",
            Step.Inspect => "Inspect your weapons", Step.ThrowWeapon => "Throw a weapon", Step.Harvest => "Cut a leaf from the coach",
            Step.Pickup => "Pick up the lettuce", Step.TossFood => "Toss the ingredient", Step.Reclaim => "Retrieve your lettuce",
            Step.Board or Step.TomatoBoard => "Use the cutting board", Step.Cut or Step.TomatoCut => "Chop on the board",
            Step.LiftFood or Step.TomatoLift => "Take the chopped pieces", Step.Serve or Step.TomatoServe => "Serve the bowl",
            Step.Donate => "Let the coach take a tomato", Step.TomatoPickup => "Pick up the tomato",
            Step.Fire => drill.Instruction, _ => "Training complete!"
        };
        public string CoachLine => reclaiming?"Follow the marker to the food you threw. Pick it up to continue.":step switch {
            Step.Move => "You're Tomato. Walk a few steps and turn your camera to find me.",
            Step.Jump => "Jump over scraps or onto worktops to get around the kitchen.",
            Step.Dash => "Face me, get close, then charge and release Shift to knock me down.",
            Step.LiftCoach => "A stunned rival can be carried. Come over and lift me.",
            Step.TossCoach => "Let go with Q. I'll land back here for weapon practice.",
            Step.SelectWeapon => "Pick a different blade. All four have the same reach and power.",
            Step.Inspect => "Tap V with your blades at rest. Watch them cross into opposite hands.",
            Step.ThrowWeapon => "Face down the aisle. Throw your weapon and wait for it to return.",
            Step.Harvest => "Come alongside me. Each full swing that touches me counts as one hit.",
            Step.Pickup or Step.TomatoPickup => "Ingredients fall loose. Anyone can pick them up first.",
            Step.TossFood => "Throw the food you're holding, then watch where it lands.",
            Step.Reclaim => "Retrieve your lettuce before taking it to the board.",
            Step.Board or Step.TomatoBoard => "Carry the raw piece to the marked cutting board.",
            Step.Cut or Step.TomatoCut => "Stay beside the board and hold attack for three knife turns.",
            Step.LiftFood or Step.TomatoLift => "Use E again to take the prepared ingredient.",
            Step.Serve => "Bring the cut lettuce to the bowl. We still need tomato.",
            Step.Donate => "You're an ingredient too. Stand next to my spinning blade for three hits.",
            Step.TomatoServe => "Add the slices to the lettuce to finish our salad.",
            Step.Fire => drill.CoachLine, _ => "Your salad is ready and the kitchen is safe."
        };
        public string Prompt => reclaiming?"E   Pick up":step switch {
            Step.Move => walked<.65f?"WASD   Move     Mouse   Look":"Mouse   Turn your view",
            Step.Jump => "Space   Jump", Step.Dash => "Hold Shift, then release", Step.LiftCoach => "E   Lift rival",
            Step.TossCoach => "Q   Throw rival", Step.SelectWeapon => "1 - 4   Switch weapon",
            Step.Inspect => "V   Inspect", Step.ThrowWeapon => "F   Throw weapon", Step.Harvest => "Hold LMB   "+Chops+" / 3 hits",
            Step.TossFood => "Q   Throw ingredient", Step.Board or Step.TomatoBoard => "E   Set on board",
            Step.Cut or Step.TomatoCut => "Hold LMB   "+Chops+" / 3 cuts", Step.Serve or Step.TomatoServe => "E   Serve",
            Step.Donate => "Approach Coach Lettuce   "+Chops+" / 3 hits", Step.Fire=>drill.Prompt, Step.Finished=>"",
            _=>"E   Pick up"
        };

        public void Begin(PvpSession owner)
        {
            session=owner;
            world=gameObject.AddComponent<SaladTutorialWorld>();
            world.Build();
            drill=gameObject.AddComponent<TutorialPanFire>();
            world.Loadout.Blade.TurnCompleted+=PlayerTurn;
            world.CoachLoadout.Blade.TurnCompleted+=CoachTurn;
            RestartLesson();
            gameObject.AddComponent<SaladTutorialHud>().Bind(this);
        }

        public void RestartLesson()
        {
            if(Paused)return;
            drill.ResetDrill();
            ingredient=SaladIngredient.Lettuce;
            LettuceServed=TomatoServed=holding=reclaiming=false;
            walked=looked=0;
            Chops=0;
            world.ResetFood();
            world.ResetPlayer();
            lastPosition=world.PlayerPosition;
            SetStep(Step.Move);
            SetControls(true);
        }

        public void ExitLesson()=>session.ExitSaladTutorial();

        internal void SetControls(bool enabled)
        {
            bool playing=enabled&&!Complete;
            world.SetInputEnabled(playing);
            if (Application.isBatchMode)return;
            Cursor.lockState=playing?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!playing;
        }

        void SetStep(Step next)
        {
            step=next;
            bladeContact=coachContact=false;
            jumpAtEntry=world.Motor.JumpSerial;
            dashAtEntry=world.Motor.DashSerial;
            inspectionsAtEntry=world.Loadout.Inspections;
            throwsAtEntry=world.Loadout.Throws;
        }

        bool Near(Vector3 p,float reach,float height=3.5f)
        {
            var delta=p-world.PlayerPosition;
            return Mathf.Abs(delta.y)<=height && delta.x*delta.x+delta.z*delta.z<=reach*reach;
        }

        void Update()
        {
            if(Paused||Complete)return;
            var k=Keyboard.current;
            var loadout=world.Loadout;
            if (k!=null)
            {
                if(k.eKey.wasPressedThisFrame)Interact();
                else if(k.qKey.wasPressedThisFrame)ThrowHeld();
                else if (!holding&&!world.CoachBusy)
                {
                    int skin=k.digit1Key.wasPressedThisFrame?0:k.digit2Key.wasPressedThisFrame?1:k.digit3Key.wasPressedThisFrame?2:k.digit4Key.wasPressedThisFrame?3:-1;
                    if(skin>=0&&skin!=loadout.Skin&&!loadout.Away)
                    { loadout.Equip(skin); if(step==Step.SelectWeapon)SetStep(Step.Inspect); }
                    if(k.vKey.wasPressedThisFrame)loadout.Inspect();
                    if(k.fKey.wasPressedThisFrame)loadout.Throw(world.Motor.ViewYaw);
                }
            }
            switch(step)
            {
                case Step.Move:
                    if (k!=null&&(k.wKey.isPressed||k.aKey.isPressed||k.sKey.isPressed||k.dKey.isPressed))
                        walked+=Vector3.ProjectOnPlane(world.PlayerPosition-lastPosition,Vector3.up).magnitude;
                    if(Mouse.current!=null)looked+=Mouse.current.delta.ReadValue().magnitude;
                    if(walked>.65f&&looked>15f)SetStep(Step.Jump);
                    break;
                case Step.Jump: if(world.Motor.JumpSerial>jumpAtEntry)SetStep(Step.Dash);break;
                case Step.Dash:
                    if(world.Motor.DashSerial>dashAtEntry && world.Motor.IsDashing && Near(world.Coach.position,1.25f,1.15f))SetStep(Step.LiftCoach);
                    break;
                case Step.Inspect: if(loadout.Inspections>inspectionsAtEntry)SetStep(Step.ThrowWeapon);break;
                case Step.ThrowWeapon: if(loadout.Throws>throwsAtEntry)SetStep(Step.Harvest);break;
                case Step.Fire:
                    if(drill.Complete){SetStep(Step.Finished);SetControls(false);world.PresentSalad();KitchenAudio.PlayUiReady();}
                    break;
            }
            lastPosition=world.PlayerPosition;
            world.SetBladeInput(!holding&&!world.CoachBusy&&!loadout.Away,step==Step.Donate&&Near(world.Coach.position,1.65f));
        }

        void LateUpdate()
        {
            if(Paused||Complete)return;
            bool thrownHit=world.Loadout.Advance(Time.deltaTime,world.CoachBounds,!holding&&!world.CoachBusy);
            world.CoachLoadout.Advance(Time.deltaTime,world.PlayerBounds,!world.CoachBusy);
            if(step==Step.Harvest)
            {
                if(thrownHit)RegisterHarvest();
                else bladeContact|=world.Loadout.Blade.IsSpinning&&!world.Loadout.Away&&world.Loadout.Touches(world.CoachBounds);
            }
            if(step==Step.Donate)
                coachContact|=world.CoachLoadout.Blade.IsSpinning&&world.CoachLoadout.Touches(world.PlayerBounds);
        }

        void PlayerTurn()
        {
            if(Paused||world.Loadout.Away)return;
            if(step==Step.Harvest&&bladeContact)RegisterHarvest();
            else if((step==Step.Cut||step==Step.TomatoCut)&&Near(world.Board.position,1.55f))
            {
                Chops++;
                world.ShowChop(Chops/(float)CutsRequired);
                KitchenAudio.PlayGroup(ingredient==SaladIngredient.Tomato?"knife_hit_tomato":"knife_hit",null,.65f);
                if(Chops==CutsRequired){world.ShowFood(ingredient,SaladLocation.BoardCut);SetStep(ingredient==SaladIngredient.Lettuce?Step.LiftFood:Step.TomatoLift);}
            }
            bladeContact=false;
        }

        void CoachTurn()
        {
            if(!Paused&&step==Step.Donate&&coachContact)RegisterHarvest();
            coachContact=false;
        }

        void RegisterHarvest()
        {
            Chops++;
            KitchenAudio.PlayGroup(ingredient==SaladIngredient.Tomato?"knife_hit_tomato":"knife_hit",null,.75f);
            if(Chops<CutsRequired)return;
            bool leaf=ingredient==SaladIngredient.Lettuce;
            var source=leaf?world.CoachBounds:world.PlayerBounds;
            Vector3 outward=Vector3.ProjectOnPlane(world.PlayerPosition-world.Coach.position,Vector3.up).normalized;
            world.DropPortion(ingredient,source.center+Vector3.up*.28f,Vector3.up*2.2f+outward*.9f);
            Chops=0;
            SetStep(leaf?Step.Pickup:Step.TomatoPickup);
        }

        void ThrowHeld()
        {
            if(step==Step.TossCoach){world.TossCoach();SetStep(Step.SelectWeapon);return;}
            if(!holding)return;
            var direction=Quaternion.Euler(0,world.Motor.ViewYaw,0)*Vector3.forward;
            world.DropPortion(ingredient,world.PlayerBounds.center+direction*.45f,direction*2.5f+Vector3.up*2f);
            holding=false;
            if(step==Step.TossFood)SetStep(Step.Reclaim);
            else {resumeAfterPickup=step;reclaiming=true;}
        }

        public void Interact()
        {
            if(Paused || Complete || Target==null)return;
            bool loose=Target==world.LooseFood;
            if(!Near(Target.position,loose?1f:1.55f))return;
            if(reclaiming){holding=true;world.ShowFood(ingredient,SaladLocation.Hand);reclaiming=false;SetStep(resumeAfterPickup);return;}
            switch(step)
            {
                case Step.LiftCoach:world.LiftCoach();SetStep(Step.TossCoach);break;
                case Step.Pickup:case Step.Reclaim:case Step.TomatoPickup:case Step.LiftFood:case Step.TomatoLift:
                    holding=true;
                    world.ShowFood(ingredient,SaladLocation.Hand);
                    KitchenAudio.PlayGroup("pickup");
                    SetStep(step==Step.Pickup?Step.TossFood:step==Step.Reclaim?Step.Board:step==Step.TomatoPickup?Step.TomatoBoard:step==Step.LiftFood?Step.Serve:Step.TomatoServe);
                    break;
                case Step.Board:case Step.TomatoBoard:
                    holding=false;Chops=0;
                    world.ShowFood(ingredient,SaladLocation.BoardWhole);
                    KitchenAudio.Play("plate_place",null,.6f);
                    SetStep(step==Step.Board?Step.Cut:Step.TomatoCut);
                    break;
                case Step.Serve:case Step.TomatoServe:
                    holding=false;
                    world.ShowFood(ingredient,SaladLocation.Bowl);
                    KitchenAudio.Play("plate_place");
                    if(ingredient==SaladIngredient.Lettuce)
                    { LettuceServed=true;ingredient=SaladIngredient.Tomato;Chops=0;SetStep(Step.Donate); }
                    else { TomatoServed=true;SetStep(Step.Fire);drill.Begin(world); }
                    break;
            }
        }
    }
}
