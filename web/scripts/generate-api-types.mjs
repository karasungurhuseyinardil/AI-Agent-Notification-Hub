// Backend sözleşmesinden (OpenAPI) TypeScript tipleri üretir.
//
//   1. Api projesini derler
//   2. `dotnet swagger tofile` ile docs/openapi/swagger.json yazar
//   3. şemadan web/src/lib/api-schema.ts dosyasını üretir
//
// Neden hazır bir araç (openapi-typescript) değil: o paket `typescript@^5.x` peer
// bağımlılığı istiyor, bu proje TypeScript 6 kullanıyor. Tüm kurulumu
// --legacy-peer-deps'e mahkûm etmemek için Swashbuckle'ın ürettiği dar OpenAPI 3.0
// alt kümesini burada çeviriyoruz. Tanımadığı bir yapı görürse tahmin etmez, hata
// verip durur — sessizce yanlış tip üretmesi, hiç üretmemesinden kötüdür.

import { execFileSync } from 'node:child_process';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptDir = dirname(fileURLToPath(import.meta.url));
const webDir = resolve(scriptDir, '..');
const repoRoot = resolve(webDir, '..');
const backendDir = join(repoRoot, 'backend');
const apiProject = join(backendDir, 'src', 'AiTaskNotifier.Api', 'AiTaskNotifier.Api.csproj');
const apiAssembly = join(backendDir, 'src', 'AiTaskNotifier.Api', 'bin', 'Debug', 'net9.0', 'AiTaskNotifier.Api.dll');
const schemaFile = join(repoRoot, 'docs', 'openapi', 'swagger.json');
const outputFile = join(webDir, 'src', 'lib', 'api-schema.ts');

const skipSchemas = new Set(['ProblemDetails', 'HttpValidationProblemDetails']);

function run(command, args, options = {}) {
  execFileSync(command, args, { stdio: 'inherit', cwd: backendDir, ...options });
}

function emitSchema() {
  run('dotnet', ['build', apiProject, '-v', 'q', '--nologo']);

  mkdirSync(dirname(schemaFile), { recursive: true });

  // ATN_SKIP_DB_INIT: `dotnet swagger` uygulamayı kurar ama dinletmez. Migration ve seed
  // o sırada çalışırsa çalışma dizininde çöp bir veritabanı ve API anahtarı bırakır.
  run('dotnet', ['swagger', 'tofile', '--output', schemaFile, apiAssembly, 'v1'], {
    env: { ...process.env, ATN_SKIP_DB_INIT: '1' },
  });
}

/** Şemadan çevrilemeyen bir yapı görüldüğünde üretimi durdurur. */
function fail(message, context) {
  throw new Error(`api-schema üretilemedi — ${message}\n  Şema parçası: ${JSON.stringify(context)}`);
}

function refName(ref, context) {
  const prefix = '#/components/schemas/';
  if (!ref.startsWith(prefix)) {
    fail(`yalnızca bileşen referansları destekleniyor, gelen: ${ref}`, context);
  }
  return ref.slice(prefix.length);
}

/** Bir OpenAPI şema düğümünü TypeScript tip ifadesine çevirir. */
function toTypeExpression(schema, context) {
  if (schema.$ref) {
    return refName(schema.$ref, context);
  }

  // UseAllOfToExtendReferenceSchemas: nullable/description bilgisi korunsun diye
  // Swashbuckle referansları tek elemanlı allOf içine sarar.
  if (schema.allOf) {
    if (schema.allOf.length !== 1) {
      fail('yalnızca tek elemanlı allOf destekleniyor', schema);
    }
    return toTypeExpression(schema.allOf[0], context);
  }

  switch (schema.type) {
    case 'string':
      return schema.enum ? schema.enum.map((value) => `'${value}'`).join(' | ') : 'string';
    case 'integer':
    case 'number':
      return 'number';
    case 'boolean':
      return 'boolean';
    case 'array':
      if (!schema.items) fail('items olmayan dizi', schema);
      return `${wrapIfUnion(toTypeExpression(schema.items, context))}[]`;
    case 'object': {
      // Sözlük: additionalProperties bir şema ise değer tipi odur, boş nesne ise bilinmez.
      const additional = schema.additionalProperties;
      if (additional && typeof additional === 'object') {
        const valueType = Object.keys(additional).length === 0
          ? 'unknown'
          : toTypeExpression(additional, context);
        return `Record<string, ${valueType}>`;
      }
      if (!schema.properties) return 'Record<string, unknown>';
      fail('gömülü nesne tanımı destekleniyor değil, ayrı bir şema olarak tanımlayın', schema);
      break;
    }
    default:
      fail(`bilinmeyen tip: ${schema.type ?? '(yok)'}`, schema);
  }

  return 'unknown';
}

function wrapIfUnion(expression) {
  return expression.includes('|') ? `(${expression})` : expression;
}

function toDocComment(schema, indent) {
  if (!schema.description) return '';
  return `${indent}/** ${schema.description.replace(/\s+/g, ' ').trim()} */\n`;
}

function emitEnum(name, schema) {
  const values = schema.enum.map((value) => `  | '${value}'`).join('\n');
  return `${toDocComment(schema, '')}export type ${name} =\n${values};\n`;
}

function emitInterface(name, schema) {
  const properties = schema.properties ?? {};
  const required = new Set(schema.required ?? []);

  const lines = Object.entries(properties).map(([propertyName, property]) => {
    // Swashbuckle `required` listesi üretmiyor; C# tarafında null alınabilen her alan
    // `nullable: true` ile işaretleniyor. Kural: nullable olmayan alan her yanıtta var.
    const isOptional = property.nullable === true && !required.has(propertyName);
    const baseType = toTypeExpression(property, { schema: name, property: propertyName });
    const type = isOptional ? `${baseType} | null` : baseType;
    return `${toDocComment(property, '  ')}  ${propertyName}${isOptional ? '?' : ''}: ${type};`;
  });

  return `${toDocComment(schema, '')}export interface ${name} {\n${lines.join('\n')}\n}\n`;
}

function generate() {
  const document = JSON.parse(readFileSync(schemaFile, 'utf8'));
  const schemas = document.components?.schemas;
  if (!schemas) fail('şemada components.schemas yok', Object.keys(document));

  const blocks = Object.entries(schemas)
    .filter(([name]) => !skipSchemas.has(name))
    .sort(([left], [right]) => left.localeCompare(right, 'en'))
    .map(([name, schema]) => (schema.enum ? emitEnum(name, schema) : emitInterface(name, schema)));

  const header = [
    '// ---------------------------------------------------------------------------',
    '// ÜRETİLMİŞ DOSYA — ELLE DÜZENLEMEYİN.',
    '// Kaynak: docs/openapi/swagger.json',
    '// Yeniden üretmek için: npm run api:types',
    '// ---------------------------------------------------------------------------',
    '',
  ].join('\n');

  writeFileSync(outputFile, `${header}\n${blocks.join('\n')}`, 'utf8');
  console.log(`api-schema.ts yazıldı — ${blocks.length} tip.`);
}

const skipBuild = process.argv.includes('--no-build');
if (!skipBuild) emitSchema();
generate();
