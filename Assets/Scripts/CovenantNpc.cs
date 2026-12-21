using UnityEngine;

namespace Covenant
{
    public sealed class CovenantNpc : MonoBehaviour
    {
        public string Name { get; private set; }
        public string Belief { get; private set; }
        public int Trust { get; private set; }
        public bool HasChosen { get; private set; }
        public string Memory { get; private set; } = "We have not made a decision together.";
        public bool WantsDisclosure { get; private set; }
        private Vector3 home;
        private Vector3 destination;
        private CharacterController body;

        public void Setup(string name, string belief, bool wantsDisclosure, Vector3 patrol)
        {
            Name = name; Belief = belief; WantsDisclosure = wantsDisclosure;
            home = transform.position; destination = home + patrol;
            body = GetComponent<CharacterController>();
        }

        public void Patrol(bool speaking)
        {
            if (speaking) return;
            Vector3 delta = destination - transform.position; delta.y = 0;
            if (delta.magnitude < 0.3f)
            {
                Vector3 old = destination; destination = home; home = old;
                return;
            }
            transform.rotation = Quaternion.LookRotation(delta.normalized);
            body.SimpleMove(delta.normalized * 1.3f);
        }

        public string Speak(bool evidence)
        {
            if (HasChosen) return Memory + " Trust: " + Trust + ".";
            return Belief + (evidence ? " What will you do with the evidence?" :
                " Find the missing ration ledger before deciding.");
        }

        public bool Choose(bool disclose, bool evidence)
        {
            if (!evidence || HasChosen) return false;
            HasChosen = true;
            Trust += disclose == WantsDisclosure ? 2 : -2;
            Memory = disclose
                ? (WantsDisclosure ? "You made the truth public. I will stand with you." :
                    "You exposed the truth, but endangered the people I protect.")
                : (WantsDisclosure ? "You withheld the truth. I will not follow you blindly." :
                    "You protected the witnesses. I will help you quietly.");
            return true;
        }
    }
}
