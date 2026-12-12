import { execFileSync } from 'node:child_process'
import { existsSync, mkdirSync, mkdtempSync, writeFileSync, readdirSync } from 'node:fs'
import { join, resolve } from 'node:path'

// 独立消费每套产物。每次使用空缓存，项目包只能来自本轮打包目录。
const run = (...args) => execFileSync('dotnet', args, { stdio: 'inherit' })
const source = process.env.YGO_EXTERNAL_NUGET || 'https://api.nuget.org/v3/index.json'
const profiles = { classic: '', edo: '.Edo', kcg: '.Kcg' }
const [only, suppliedFeed] = process.argv.slice(2)
if (only && !(only in profiles)) throw new Error('Unknown native profile')
mkdirSync('artifacts', { recursive: true })
const root = mkdtempSync(resolve('artifacts/package-check-'))

for (const [profile, suffix] of Object.entries(profiles)) {
  if (only && profile !== only) continue
  const consumer = join(root, profile)
  const feed = suppliedFeed ? resolve(suppliedFeed) : join(consumer, 'feed')
  mkdirSync(consumer)
  const ids = ['YGOProSharp.Abstractions', 'YGOProSharp.Native' + suffix, 'YGOProSharp.NativeApi' + suffix]
  if (!suppliedFeed) {
    for (const id of ids)
      run('pack', join(id, id + '.csproj'), '-c', 'Release', '-o', feed)
  }
  const packages = readdirSync(feed)
  const api = ids[2]
  const packageName = packages.find(f => f.startsWith(api + '.') && f.endsWith('.nupkg'))
  if (!packageName) throw new Error('Missing ' + api)
  const version = packageName.slice(api.length + 1, -6)
  for (const id of ids)
    if (!existsSync(join(feed, id + '.' + version + '.nupkg'))) throw new Error('Missing matching package ' + id)

  const escapeXml = s => s.replaceAll('&', '&amp;').replaceAll('"', '&quot;').replaceAll('<', '&lt;')
  const config = join(consumer, 'NuGet.Config')
  writeFileSync(config, `<configuration>
    <packageSources><clear/>
      <add key="built" value="${escapeXml(feed)}" />
      <add key="external" value="${escapeXml(source)}" />
    </packageSources>
    <packageSourceMapping>
      <packageSource key="built"><package pattern="YGOProSharp.*" /></packageSource>
      <packageSource key="external"><package pattern="Microsoft.*" /><package pattern="System.*" /></packageSource>
    </packageSourceMapping>
  </configuration>`)
  const project = join(consumer, 'Consumer.csproj')
  writeFileSync(project, `<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup>
    <ItemGroup>
      <PackageReference Include="${api}" Version="[${version}]" />
      <PackageReference Include="${ids[1]}" Version="[${version}]" />
    </ItemGroup>
  </Project>`)
  const prefix = suffix.slice(1)
  writeFileSync(join(consumer, 'Program.cs'), suffix ? `using ${api};
    _ = ${prefix}DuelSession.GetVersion();
    using var duel = ${prefix}DuelSession.Create(new ${prefix}DuelOptions
        { CardReader = _ => null, ScriptReader = _ => null });
    _ = duel.QueryField();` : `using YGOProSharp.NativeApi;
    using YGOProSharp.Abstractions.Ocg;
    using var runtime = new NativeOcgRuntime();
    var data = new EmptyData();
    runtime.Initialize(new OcgRuntimeOptions(".", ".", "", data, data));
    using var duel = runtime.DuelFactory.Create(1234u);
    duel.InitPlayers(8000, 5, 1);
    sealed class EmptyData : ICardDataProvider, IScriptProvider {
        public bool TryGetCardData(uint code, out OcgCardData data) { data = default; return false; }
        public bool TryGetScript(string file, out byte[] script) { script = []; return false; }
    }`)
  const output = join(consumer, 'out')
  run('restore', project, '--packages', join(consumer, 'cache'), '--configfile', config, '--no-http-cache')
  run('publish', project, '-c', 'Release', '-o', output, '--no-restore')
  run(join(output, 'Consumer.dll'))
}
