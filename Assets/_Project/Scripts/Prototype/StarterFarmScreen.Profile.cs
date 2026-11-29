using System.Collections;
using FarmLand.Empire.Networking;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private TextField profileDisplayName;
        private TextField profileFarmName;
        private Label profileStatus;
        private Button saveProfile;
        private FarmPlayerProfile playerProfile;

        private void BuildProfilePanel()
        {
            var panel = new Foldout { text = "Player profile", value = false };
            profileDisplayName = new TextField("Display name") { maxLength = 32 };
            profileFarmName = new TextField("Farm name") { maxLength = 48 };
            saveProfile = new Button(() => StartCoroutine(LoadOrSaveProfile(true))) { text = "Save profile" };
            profileStatus = new Label();
            profileStatus.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(profileDisplayName);
            panel.Add(profileFarmName);
            panel.Add(saveProfile);
            panel.Add(new Button(() => StartCoroutine(LoadOrSaveProfile(false))) { text = "Reload profile" });
            panel.Add(profileStatus);
            panel.RegisterValueChangedCallback(change =>
            {
                if (change.newValue && change.target == panel)
                    StartCoroutine(LoadOrSaveProfile(false));
            });
            controls.Add(panel);
            DisplayProfile(null);
        }

        private IEnumerator LoadOrSaveProfile(bool save)
        {
            if (busy || session?.SignedIn != true || (save && playerProfile == null)) yield break;
            busy = true;
            Render();
            profileStatus.text = save ? "Saving profile…" : "Loading profile…";

            try
            {
                FarmPlayerProfile result = null;
                long status = 0;
                if (save)
                {
                    int revision = playerProfile.Revision;
                    string name = profileDisplayName.value;
                    string farmName = profileFarmName.value;
                    yield return WithAccountToken((token, complete) => api.SaveProfile(token, name, farmName, revision,
                        (code, profile) => { result = profile; complete(code); }), code => status = code);
                }
                else
                {
                    yield return WithAccountToken((token, complete) => api.LoadProfile(token,
                        (code, profile) => { result = profile; complete(code); }), code => status = code);
                }

                if (result != null) DisplayProfile(result);
                profileStatus.text = status == 409 && result != null
                    ? "The profile changed on another device. The latest names are shown."
                    : result == null ? "Could not confirm the profile. Reload it to check the saved names."
                    : save ? "Profile saved." : string.Empty;
            }
            finally
            {
                busy = false;
                Render();
            }
        }

        private void DisplayProfile(FarmPlayerProfile profile)
        {
            playerProfile = profile;
            if (profileDisplayName == null) return;
            profileDisplayName.SetValueWithoutNotify(profile?.DisplayName ?? string.Empty);
            profileFarmName.SetValueWithoutNotify(profile?.FarmName ?? string.Empty);
            profileDisplayName.SetEnabled(profile != null);
            profileFarmName.SetEnabled(profile != null);
            saveProfile.SetEnabled(profile != null);
            profileStatus.text = string.Empty;
        }
    }
}
