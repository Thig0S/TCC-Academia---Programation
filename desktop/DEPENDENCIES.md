# Baseline de dependências desktop

Baseline criada para a Change `desktop` (Windows x64). Os pins abaixo são isolados
desta pasta; não alteram a baseline web nem a do backend existente.

| Componente | Versão fixada | Licença declarada | Fonte |
| --- | --- | --- | --- |
| Rust toolchain | 1.100.1 (`x86_64-pc-windows-msvc`) | — | [rust-lang.org](https://www.rust-lang.org/) |
| MSRV do aplicativo | 1.92 | — | [política MSRV Tauri 2.12+](https://v2.tauri.app/blog/tauri-2-12/) |
| `tauri` | 2.13.0 | Apache-2.0 OR MIT | [crates.io](https://crates.io/crates/tauri/2.13.0) |
| `tauri-build` | 2.8.0 | Apache-2.0 OR MIT | [crates.io](https://crates.io/crates/tauri-build/2.8.0) |
| `tauri-plugin-single-instance` | 2.5.5 | Apache-2.0 OR MIT | [crates.io](https://crates.io/crates/tauri-plugin-single-instance/2.5.5) |
| `reqwest` | 0.13.5 | MIT OR Apache-2.0 | [crates.io](https://crates.io/crates/reqwest/0.13.5) |
| `windows` | 0.101.0 | MIT OR Apache-2.0 | [crates.io](https://crates.io/crates/windows/0.101.0) |
| `@tauri-apps/api` | 2.13.0 | Apache-2.0 OR MIT | [npm](https://www.npmjs.com/package/@tauri-apps/api/v/2.13.0) |
| `@tauri-apps/cli` | 2.13.0 | Apache-2.0 OR MIT | [npm](https://www.npmjs.com/package/@tauri-apps/cli/v/2.13.0) |

## Evidências e limites desta verificação

- `cargo generate-lockfile` resolveu 482 pacotes, respeitando Rust 1.92, e gravou
  `Cargo.lock`. `cargo metadata --locked` confirmou os pins diretos e seus metadados
  de licença. A resolução foi feita em 1º de dezembro de 2026 com Cargo 1.100.1.
- `npm install --package-lock-only --ignore-scripts --no-audit --no-fund` gerou o
  lockfile isolado. `npm audit --package-lock-only` reportou zero vulnerabilidades
  para essas dependências npm.
- `cargo check --locked --manifest-path desktop/Cargo.toml` passou em Windows x64
  com MSVC 17.14.45. O esqueleto ainda não referencia as dependências em código,
  portanto Cargo reporta avisos de dependências não usadas; os pins serão consumidos
  pelas tarefas de implementação seguintes.
- `cargo audit --file desktop/Cargo.lock` examinou 483 dependências usando a base
  RustSec disponível em 1º de dezembro de 2026. Não reportou vulnerabilidades, mas
  reportou quatro avisos `unmaintained`, sem correção disponível: `chrono 0.4.45`
  ([RUSTSEC-2026-0543](https://rustsec.org/advisories/RUSTSEC-2026-0543)),
  `zbus_names 4.3.5` ([RUSTSEC-2026-0371](https://rustsec.org/advisories/RUSTSEC-2026-0371)),
  `zvariant 5.15.1` ([RUSTSEC-2026-0370](https://rustsec.org/advisories/RUSTSEC-2026-0370)) e
  `zvariant_derive 5.15.1` ([RUSTSEC-2026-0372](https://rustsec.org/advisories/RUSTSEC-2026-0372)).
  `cargo tree --target x86_64-pc-windows-msvc --invert` não encontrou esses crates
  no grafo ativo do alvo Windows; permanecem no lockfile por dependências de outras
  plataformas. A resolução/build e os metadados de licença não equivalem a uma
  aprovação geral de licenças transitivas nem eliminam esses avisos de manutenção.
- Baselines observadas: Angular 22.2.6, Node 24.21.0 / npm 11.19.0 (requisito
  declarado Node `>=24.15.0 <25.0.0`) e .NET SDK 10.0.404. Os pacotes desktop
  mantêm manifesto/lockfile próprios. Para publicar API e Importador como `win-x64`
  com `RestoreLockedMode=true`, os lockfiles dos projetos .NET receberam somente os
  targets `net10.0/win-x64`; versões/resoluções existentes do target `net10.0` não
  foram alteradas. O publish autocontido dos dois projetos passou depois da inclusão.
