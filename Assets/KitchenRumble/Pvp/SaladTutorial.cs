using UnityEngine;
using UnityEngine.InputSystem;

namespace KitchenRumble.Pvp
{
    public enum SaladIngredient { Lettuce, Tomato }
    public enum SaladLocation { Supply, Hand, BoardWhole, BoardCut, Bowl }

    public sealed class SaladTutorial : MonoBehaviour
    {
        enum Step { GetProduce, PlaceOnBoard, Cut, LiftFromBoard, Serve, Finished }

        const int CutsRequired = 3;
        const float Reach = 1.55f;
        PvpSession session;
        SaladTutorialWorld world;
        Step step;
        SaladIngredient ingredient;

        public int Chops { get; private set; }
        public bool LettuceServed { get; private set; }
        public bool TomatoServed => Complete;
        public bool Complete => step == Step.Finished;
        public bool Paused => session == null || session.MatchMenuOpen;
        string Produce => ingredient == SaladIngredient.Lettuce ? "lettuce" : "tomato";

        public Transform Target
        {
            get
            {
                if (world == null || Complete) return null;
                if (step == Step.GetProduce) return world.Supply;
                return step == Step.Serve ? world.Bowl : world.Board;
            }
        }

        public string Instruction => step switch
        {
            Step.GetProduce => "Pick up the " + Produce,
            Step.PlaceOnBoard => "Set it on the cutting board",
            Step.Cut => "Chop the " + Produce,
            Step.LiftFromBoard => "Pick up the chopped " + Produce,
            Step.Serve => "Add it to the salad bowl",
            _ => "Salad served!"
        };

        public string CoachLine => step switch
        {
            Step.GetProduce when LettuceServed => "The greens are in. Pick up the tomato from the same plate.",
            Step.GetProduce => "I'm Chef Bun. Follow the arrow to pick up your lettuce.",
            Step.PlaceOnBoard => "Use the board in the middle. Set the " + Produce + " down there.",
            Step.Cut => "Watch my knife. Give yours three separate clicks.",
            Step.LiftFromBoard => "Nice cuts! Pick up the pieces from the board.",
            Step.Serve when LettuceServed => "Add the tomato to the greens to finish our salad.",
            Step.Serve => "The bowl is to your right. Drop the greens straight in.",
            _ => "That's our order! Fresh lettuce, sliced tomato, and you did the knife work."
        };

        public string Prompt
        {
            get
            {
                if (Complete) return "";
                if (!WithinReach())
                {
                    string station = step == Step.GetProduce ? "produce plate" : step == Step.Serve ? "bowl" : "cutting board";
                    return "WASD   Move to the " + station;
                }
                return step switch
                {
                    Step.PlaceOnBoard => "[E]   Set down",
                    Step.Cut => "[LMB]   Chop   " + Chops + " / " + CutsRequired,
                    Step.Serve => "[E]   Add to bowl",
                    _ => "[E]   Pick up"
                };
            }
        }

        public void Begin(PvpSession owner)
        {
            session = owner;
            world = gameObject.AddComponent<SaladTutorialWorld>();
            world.Build();
            RestartLesson();
            gameObject.AddComponent<SaladTutorialHud>().Bind(this);
        }

        public void RestartLesson()
        {
            if (Paused) return;
            ingredient = SaladIngredient.Lettuce;
            LettuceServed = false;
            Chops = 0;
            world.ShowFood(SaladIngredient.Lettuce, SaladLocation.Supply);
            world.ShowFood(SaladIngredient.Tomato, SaladLocation.Supply);
            world.ResetPlayer();
            SetStep(Step.GetProduce);
            SetControls(true);
        }

        public void ExitLesson() => session.ExitSaladTutorial();

        internal void SetControls(bool enabled)
        {
            bool playing = enabled && !Complete;
            world.SetInputEnabled(playing);
            if (Application.isBatchMode) return;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
        }

        void Update()
        {
            if (Paused || Complete) return;
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) Interact();
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Chop();
        }

        bool WithinReach()
        {
            Transform target = Target;
            if (target == null) return false;
            Vector3 player = world.PlayerPosition;
            if (Mathf.Abs(player.y - target.position.y) > 1.6f) return false;
            float distance = HorizontalDistanceSquared(player, target.position);
            if (distance > Reach * Reach) return false;
            // All three stations share one island. E acts at the station the player approached.
            float nearest = Mathf.Min(HorizontalDistanceSquared(player, world.Supply.position),
                Mathf.Min(HorizontalDistanceSquared(player, world.Board.position), HorizontalDistanceSquared(player, world.Bowl.position)));
            return distance <= nearest + .05f;
        }

        static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x*x + z*z;
        }

        void SetStep(Step next)
        {
            step = next;
            world.CueCoach(Complete ? world.Bowl : Target);
        }

        public void Interact()
        {
            if (Paused || !WithinReach()) return;
            switch (step)
            {
                case Step.GetProduce:
                    world.ShowFood(ingredient, SaladLocation.Hand);
                    KitchenAudio.PlayGroup("pickup");
                    SetStep(Step.PlaceOnBoard);
                    break;
                case Step.PlaceOnBoard:
                    world.ShowFood(ingredient, SaladLocation.BoardWhole);
                    KitchenAudio.Play("plate_place", null, .6f);
                    SetStep(Step.Cut);
                    break;
                case Step.LiftFromBoard:
                    world.ShowFood(ingredient, SaladLocation.Hand);
                    KitchenAudio.PlayGroup("pickup");
                    SetStep(Step.Serve);
                    break;
                case Step.Serve:
                    world.ShowFood(ingredient, SaladLocation.Bowl);
                    KitchenAudio.Play("plate_place");
                    if (ingredient == SaladIngredient.Lettuce)
                    {
                        LettuceServed = true;
                        ingredient = SaladIngredient.Tomato;
                        Chops = 0;
                        SetStep(Step.GetProduce);
                    }
                    else
                    {
                        SetStep(Step.Finished);
                        SetControls(false);
                        world.PresentSalad();
                        KitchenAudio.PlayUiReady();
                    }
                    break;
            }
        }

        public void Chop()
        {
            if (Paused || step != Step.Cut || !WithinReach()) return;
            Chops++;
            world.ShowChop((float)Chops / CutsRequired);
            KitchenAudio.PlayGroup(ingredient == SaladIngredient.Tomato ? "knife_hit_tomato" : "knife_hit", null, .75f);
            if (Chops < CutsRequired) return;
            world.ShowFood(ingredient, SaladLocation.BoardCut);
            SetStep(Step.LiftFromBoard);
        }
    }
}
