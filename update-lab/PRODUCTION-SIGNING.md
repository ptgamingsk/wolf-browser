# Production signing gate — owner key provisioned, activation pending

The owner supplied the RSA-3072 public key. Its SHA-256 SPKI fingerprint is `d28362d3ee8549b353bf087dcfef0b3e28e78cb5fdff661f1bff0e24fc4cfb34`. Only that public key is pinned in NativeUpdate.cs. The encrypted private key and password remain exclusively on the owner's machine. The private key has not been accessed or verified; matching is checked when the offline signer is run.

The native worker remains disabled by NativeUpdateActivationApproved=false, independently of local opt-in. The CI controller is not distributed. A production controller, guarded process shutdown/restart coordination, durable rollback journal, signed backup retention, release channel and key rotation/revocation must be reviewed before activation. A manifest signature is not Windows Authenticode.

The offline sign-native.mjs accepts an encrypted PEM and reads the password through local stdin. Never include a password in command arguments, a GitHub secret, logs, or chat. The signer checks the private key's public fingerprint against the pinned key before signing. Only sign reviewed exact installer bytes, then publish the exact asset and matching wolf-update-native.json after the release gate. No production signature or release exists yet.
