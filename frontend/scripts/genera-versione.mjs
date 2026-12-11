// Genera src/environments/versione.ts dal file VERSION della radice (docs/versioning.md).
// In CI aggiunge numero di run e SHA breve, in locale "dev".
import { readFileSync, writeFileSync } from 'node:fs';

const leggi = (percorso) => readFileSync(new URL(percorso, import.meta.url), 'utf8');

const versione = leggi('../../VERSION').trim();
if (!/^\d+\.\d+\.\d+$/.test(versione)) {
  console.error(`VERSION deve contenere una versione X.Y.Z, trovato "${versione}".`);
  process.exit(1);
}

const versionePacchetto = JSON.parse(leggi('../package.json')).version;
if (versionePacchetto !== versione) {
  console.error(
    `VERSION (${versione}) e frontend/package.json (${versionePacchetto}) non coincidono: ` +
      `in frontend/ eseguire "npm version ${versione} --no-git-tag-version".`,
  );
  process.exit(1);
}

const { GITHUB_RUN_NUMBER: run, GITHUB_SHA: sha } = process.env;
const completa = `${versione}+${run && sha ? `${run}.${sha.slice(0, 7)}` : 'dev'}`;

writeFileSync(
  new URL('../src/environments/versione.ts', import.meta.url),
  `export const versione = '${completa}';\n`,
);
console.log(`Versione ${completa}`);
