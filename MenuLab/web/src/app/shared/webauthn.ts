/**
 * Browser WebAuthn helpers for passkeys. The API sends standard JSON options and accepts the JSON form of the
 * credential (PublicKeyCredential.toJSON()), as produced by modern browsers.
 */
type JsonCapableCredential = typeof PublicKeyCredential & {
  parseCreationOptionsFromJSON(json: unknown): PublicKeyCredentialCreationOptions;
  parseRequestOptionsFromJSON(json: unknown): PublicKeyCredentialRequestOptions;
};

export function passkeysSupported(): boolean {
  return typeof window !== 'undefined' && 'PublicKeyCredential' in window
    && typeof (PublicKeyCredential as Partial<JsonCapableCredential>).parseRequestOptionsFromJSON === 'function';
}

export async function createPasskey(optionsJson: string): Promise<string> {
  const publicKey = (PublicKeyCredential as JsonCapableCredential).parseCreationOptionsFromJSON(JSON.parse(optionsJson));
  const credential = (await navigator.credentials.create({ publicKey })) as PublicKeyCredential;
  return JSON.stringify(credential.toJSON());
}

export async function getPasskey(optionsJson: string): Promise<string> {
  const publicKey = (PublicKeyCredential as JsonCapableCredential).parseRequestOptionsFromJSON(JSON.parse(optionsJson));
  const credential = (await navigator.credentials.get({ publicKey })) as PublicKeyCredential;
  return JSON.stringify(credential.toJSON());
}
