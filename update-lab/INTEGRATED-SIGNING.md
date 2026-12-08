# WOLF 0.4.6 automatic update candidate

After the exact successful build, review the installer and run sign-integrated.ps1 on the owner's trusted PC. It uses the existing encrypted key and writes both the forward and exact-version recovery manifests. Neither signature is Authenticode. The signed release needs numeric tag v0.4.6 and a dedicated wolf-native-channel asset; no channel is published automatically. The candidate enables automatic checking and installation in source. Do not publish it until real installation tests pass and the maintainer signs the exact installer. WOLF Sync remains a disconnected preview.

0.4.6 includes WOLF Account and WOLF Cloud development controls. The provider configuration is null by design. Do not claim cloud activation or publish as a completed cloud release before security rules and real synthetic account acceptance.
