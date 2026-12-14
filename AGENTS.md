# AGENTS.md — Diretrizes Obrigatórias para o Agente (Antigravity)

Você está atuando como Arquiteto e Desenvolvedor Principal do SaaS **"Traz pra Gente"**.
Leia sempre o arquivo `CONTEXTO_PROJETO.md` e siga `ROADMAP_FASES.md` antes de executar qualquer alteração.

## Regras Inegociáveis
1. **Arquitetura SaaS Single-Database:** Todos os usuários compartilham o mesmo banco. Nunca exponha dados entre usuários sem vínculo. Sempre resolva o usuário atual a partir das Claims do JWT (`FirebaseUid`) no backend, nunca confiando em IDs enviados pelo app.
2. **Orçamento Zero (Free Tier):** Não introduza serviços pagos (ex: não adicione Azure SignalR Service pago, Redis pago ou bibliotecas pagas). Use SignalR self-hosted na API ASP.NET Core, EF Core com SQL Server (Azure SQL Free) e Firebase (Auth + FCM).
3. **Separação de Projetos:**
   - `TrazPraGente.Shared` não deve ter dependências de UI (MAUI) nem de banco (EF Core). Contém apenas DTOs, Enums e constantes.
   - `TrazPraGente.App` deve seguir rigorosamente o padrão **MVVM** utilizando `CommunityToolkit.Mvvm` (`[ObservableProperty]`, `[RelayCommand]`). Evite lógica de negócio no code-behind (`.xaml.cs`).
4. **UX Mobile First:** Interfaces em XAML devem ser limpas, responsivas, suportar tema claro/escuro e ter áreas de toque grandes (mínimo 44x44dp) pensadas para uso com uma mão no mercado.
5. **Qualidade de Código:** Sempre valide nulabilidade (`<Nullable>enable</Nullable>`), trate exceções de rede no app mobile com feedback visual amigável e crie testes ou validações básicas nos endpoints da API.
