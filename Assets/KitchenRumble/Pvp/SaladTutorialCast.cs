using System;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld
    {
        void BuildCharacters()
        {
            // These are the same authored instances that PvpGame selects in the handoff scene.
            // Returning to the lobby reloads that scene, restoring their original placements.
            Transform tomato = null, bun = null;
            foreach (var candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != gameObject.scene) continue;
                switch (candidate.name)
                {
                    case "Tomato": tomato = candidate; break;
                    case "Bun": bun = candidate; break;
                    case "Steak":
                    case "Cheese": candidate.gameObject.SetActive(false); break;
                }
            }
            if (tomato == null || bun == null) throw new InvalidOperationException("The teaching kitchen needs its scene Tomato and Bun.");
            motor = tomato.GetComponent<ThirdPersonController>();
            if (motor == null) throw new InvalidOperationException("The scene Tomato is missing its player controller.");

            foreach (var controller in FindObjectsByType<ThirdPersonController>(FindObjectsSortMode.None))
                if (controller != motor) controller.gameObject.SetActive(false);

            tomato.SetParent(world, true);
            tomato.localPosition = Spawn;
            tomato.localRotation = Quaternion.identity;
            tomato.name = "Tomato apprentice";
            tomato.gameObject.SetActive(true);
            foreach (var weapon in tomato.GetComponentsInChildren<SideKnife>(true))
                weapon.gameObject.SetActive(false);

            motor.cameraTransform = view.transform;
            motor.NetworkDriven = false;
            motor.LocalView = true;
            motor.aimOffset = Vector3.up * .95f;
            motor.cameraDistance = 2.8f;
            motor.hoverAmplitude = .05f;
            motor.moveSpeed = 3.6f;
            motor.enabled = true;
            tomato.GetComponent<FoodFace>()?.Refresh();
            var playerBounds = tomato.GetComponent<BoxCollider>();
            hand = Node("Held ingredient", tomato, playerBounds.center + new Vector3(playerBounds.size.x * .65f, 0, .22f));
            // Held ingredients keep the same visual scale as on the board, independent of Tomato's FBX scale.
            var scale = tomato.lossyScale;
            hand.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

            Coach = Node("Chef Bun", world, CoachStart);
            Coach.rotation = Quaternion.identity;
            bun.SetParent(Coach, true);
            bun.localPosition = Vector3.zero;
            bun.localRotation = Quaternion.identity;
            bun.name = "Ingredient body";
            bun.gameObject.SetActive(true);
            var bunRenderer = bun.GetComponentInChildren<MeshRenderer>();
            float width = Mathf.Max(bunRenderer.bounds.size.x, bunRenderer.bounds.size.z);
            if (width > .01f) bun.localScale *= .92f / width;
            var face = Coach.gameObject.AddComponent<FoodFace>();
            face.Refresh();
            var body = bun.GetComponentInChildren<MeshRenderer>().bounds;
            coachArm = Node("Demo knife grip", Coach, new Vector3(-body.extents.x * .95f, body.center.y - Coach.position.y, .04f));
            var knife = Model(assets.knife, coachArm, Vector3.zero, body.size.x * .58f, 0, true);
            knife.localRotation = Quaternion.Euler(55, 0, -22);
            Coach.localRotation = Quaternion.Euler(0, 180, 0);
            coachTarget = Supply;
        }

    }
}
