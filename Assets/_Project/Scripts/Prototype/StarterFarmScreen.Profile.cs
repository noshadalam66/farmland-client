using System.Collections;
using FarmLand.Empire.Networking;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout profilePanel;
        private Foldout privacyPanel;
        private Toggle confirmAccountDeletion;
        private TextField profileDisplayName;
        private TextField profileFarmName;
        private Label profileStatus;
        private Button saveProfile;
        private FarmPlayerProfile playerProfile;

        private void BuildProfilePanel()
        {
            var panel = profilePanel = new Foldout { text = "Player profile", value = false };
            BindLabel(value => panel.text = value, "Player profile", "Perfil del jugador");
            profileDisplayName = new TextField("Display name") { maxLength = 32 };
            profileFarmName = new TextField("Farm name") { maxLength = 48 };
            BindLabel(value => profileDisplayName.label = value, "Display name", "Nombre público");
            BindLabel(value => profileFarmName.label = value, "Farm name", "Nombre de la granja");
            saveProfile = LocalizedText(new Button(() => StartCoroutine(LoadOrSaveProfile(true))), "Save profile", "Guardar perfil");
            profileStatus = new Label();
            profileStatus.style.whiteSpace = WhiteSpace.Normal;
            panel.Add(profileDisplayName);
            panel.Add(profileFarmName);
            panel.Add(saveProfile);
            panel.Add(LocalizedText(new Button(() => StartCoroutine(LoadOrSaveProfile(false))), "Reload profile", "Recargar perfil"));
            panel.Add(profileStatus);
            panel.RegisterValueChangedCallback(change =>
            {
                if (change.newValue && change.target == panel)
                    StartCoroutine(LoadOrSaveProfile(false));
            });
            controls.Add(panel);
            var privacy = privacyPanel = new Foldout { text = "Account and privacy", value = false };
            BindLabel(value => privacy.text = value, "Account and privacy", "Cuenta y privacidad");
            privacy.Add(LocalizedText(new Label { style = { whiteSpace = WhiteSpace.Normal } },
                "Deleting your account removes your profile, farm progress, and generated world.",
                "Al eliminar tu cuenta se borrarán tu perfil, el progreso de tu granja y el mundo generado."));
            privacy.Add(LocalizedText(new Label { style = { whiteSpace = WhiteSpace.Normal } },
                "Sign in again before deleting if you have been signed in for more than five minutes.",
                "Si han pasado más de cinco minutos desde que iniciaste sesión, vuelve a iniciar sesión."));
            confirmAccountDeletion = new Toggle();
            BindLabel(value => confirmAccountDeletion.text = value, "Confirm permanent deletion", "Confirmar eliminación permanente");
            privacy.Add(confirmAccountDeletion);
            var delete = LocalizedText(new Button(() => StartCoroutine(DeletePlayerAccount())),
                "Permanently delete account", "Eliminar la cuenta permanentemente");
            delete.SetEnabled(false);
            confirmAccountDeletion.RegisterValueChangedCallback(change => delete.SetEnabled(change.newValue));
            privacy.RegisterValueChangedCallback(change =>
            {
                if (change.target == privacy && !change.newValue) confirmAccountDeletion.value = false;
            });
            privacy.Add(delete);
            controls.Add(privacy);
            DisplayProfile(null);
        }

        private IEnumerator DeletePlayerAccount()
        {
            if (busy || pending != null || session?.SignedIn != true || !confirmAccountDeletion.value) yield break;
            confirmAccountDeletion.value = false;
            busy = true;
            Render();
            status.text = Translate("Deleting your account…", "Eliminando tu cuenta…");
            try
            {
                long code = 0;
                yield return WithAccountToken((token, complete) =>
                    api.DeleteAccount(token, complete), value => code = value);
                if (code == 204) SignOut();
                status.text = code switch
                {
                    204 => Translate("Your account was deleted.", "Se eliminó tu cuenta."),
                    403 => Translate("Sign out and sign in again to confirm account deletion.", "Cierra sesión y vuelve a iniciarla para confirmar la eliminación."),
                    409 => Translate("Wait for terrain generation to finish before deleting your account.", "Espera a que termine la generación del terreno antes de eliminar tu cuenta."),
                    _ => Translate("Deletion could not be confirmed. Try again.", "No se pudo confirmar la eliminación. Inténtalo de nuevo.")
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
            if (profile == null && confirmAccountDeletion != null) confirmAccountDeletion.value = false;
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
