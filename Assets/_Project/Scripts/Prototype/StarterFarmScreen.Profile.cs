using System.Collections;
using FarmLand.Empire.Networking;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout profilePanel;
        private Foldout privacyPanel;
        private TextField profileDisplayName;
        private TextField profileFarmName;
        private Label profileStatus;
        private Button saveProfile;
        private FarmPlayerProfile playerProfile;

        private void BuildProfilePanel()
        {
            var panel = profilePanel = new Foldout { text = "Player profile", value = false };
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
            var privacy = privacyPanel = new Foldout { text = "Account and privacy", value = false };
            privacy.Add(new Label("Deleting your account removes your profile, farm progress, and generated world.")
                { style = { whiteSpace = WhiteSpace.Normal } });
            privacy.Add(new Label("Sign in again before deleting if you have been signed in for more than five minutes.")
                { style = { whiteSpace = WhiteSpace.Normal } });
            privacy.Add(new Button(() => StartCoroutine(DeletePlayerAccount())) { text = "Permanently delete account" });
            controls.Add(privacy);
            DisplayProfile(null);
        }

        private IEnumerator DeletePlayerAccount()
        {
            if (busy || pending != null || session?.SignedIn != true) yield break;
            busy = true;
            Render();
            status.text = "Deleting your account…";
            try
            {
                long code = 0;
                yield return WithAccountToken((token, complete) =>
                    api.DeleteAccount(token, complete), value => code = value);
                if (code == 204) SignOut();
                status.text = code switch
                {
                    204 => "Your account was deleted.",
                    403 => "Sign out and sign in again to confirm account deletion.",
                    409 => "Wait for terrain generation to finish before deleting your account.",
                    _ => "Deletion could not be confirmed. Try again."
                };
            }
            finally
            {
                busy = false;
                Render();
            }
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
