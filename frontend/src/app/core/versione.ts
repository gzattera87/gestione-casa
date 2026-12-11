import { versione } from '../../environments/versione';

/** Versione completa dell'app (es. 1.0.0+45.abc1234), generata al build: vedi docs/versioning.md. */
export const versioneApp: string = versione;

/** true se le due versioni hanno la stessa parte semantica: i metadati di build dopo il `+` non contano. */
export function stessaVersioneSemantica(a: string, b: string): boolean {
  return a.split('+')[0] === b.split('+')[0];
}
