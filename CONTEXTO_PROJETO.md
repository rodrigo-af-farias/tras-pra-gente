# CONTEXTO DO PROJETO: Traz pra Gente (SaaS)

## 1. Visão Geral do Produto
- **Nome:** Traz pra Gente
- **Tipo:** SaaS B2C Multi-Tenant (Single-Database — um único banco de dados e infraestrutura atendendo todos os usuários globalmente).
- **Proposta de Valor:** Aplicativo mobile ágil para que uma pessoa peça a outra (ou a um grupo) o que trazer para casa ou para um encontro (ex: esposa em casa pede 10 pães, café e manteiga ao marido na rua; amigo pede carvão e linguiça para churrasco), com check-list em tempo real e notificações push.
- **Regra de Ouro UX:** Máximo de 3 toques para enviar um pedido e 1 toque para riscar um item no mercado.

## 2. Arquitetura e Stack Tecnológica (Custo Zero / Free Tier)
- **Frontend Mobile:** .NET MAUI (C# / XAML) gerando pacotes nativos para Android (`.aab`/`.apk`) e iOS (`.ipa`).
- **Backend API:** ASP.NET Core Web API (.NET 9 / .NET 10) hospedado no **Azure App Service (Plano Gratuito F1)**.
- **Banco de Dados:** **Azure SQL Database (Free Offer)** ou **Supabase (PostgreSQL Free)** via Entity Framework Core.
- **Tempo Real:** **SignalR** embutido na própria API ASP.NET Core (sem custo extra de Azure SignalR Service) para atualização instantânea do check-list enquanto alguém risca itens no mercado.
- **Autenticação:** **Firebase Authentication** (Plano Spark gratuito até 50k MAU):
  - **Android:** Login com Google (`Google Sign-In`).
  - **iOS:** Login com Apple (`Sign in with Apple` — obrigatório pela Guideline 4.8 da App Store) + opção Google.
  - A API valida o JWT Token emitido pelo Firebase usando `FirebaseAdmin` SDK e identifica o usuário pelo `FirebaseUid`.
- **Notificações Push:** **Firebase Cloud Messaging (FCM)** integrado ao APNs (Apple) e Android.
- **CI/CD e Repositório:** **GitHub + GitHub Actions** (repositório privado gratuito):
  - Android compila em `ubuntu-latest` (custo 1x na cota gratuita de 2.000 min/mês).
  - iOS compila em `macos-latest` **apenas sob demanda (`workflow_dispatch`) ou tags de release** (pois agentes macOS consomem 10x minutos da cota).

## 3. Estrutura da Solution (.NET)
```text
TrazPraGente.sln
├── TrazPraGente.App          (.NET MAUI - Android & iOS)
│   ├── Views/                  (LoginPage, HomePage, NovoPedidoPage, MercadoPage, ContatosPage, PerfilPage, HistoricoPage)
│   ├── ViewModels/             (CommunityToolkit.Mvvm)
│   ├── Services/               (ApiService, FirebaseAuthService, SignalRService, PushService)
│   └── Platforms/              (Android / iOS)
├── TrazPraGente.Api          (ASP.NET Core Web API)
│   ├── Controllers/            (UsuariosController, ConexoesController, GruposController, PedidosController)
│   ├── Hubs/                   (PedidoHub.cs - SignalR)
│   ├── Data/                   (AppDbContext.cs + Migrations)
│   ├── Entities/               (Usuario, Conexao, Grupo, GrupoMembro, Pedido, PedidoItem)
│   └── Services/               (FcmPushService.cs)
└── TrazPraGente.Shared       (Class Library compartilhada entre App e Api)
    ├── DTOs/                   (Requests e Responses)
    └── Enums/                  (StatusPedido, StatusConexao, PlanoUsuario)
```

## 4. Modelagem do Banco de Dados (Modelo Híbrido: Pessoas + Grupos)
Para não engessar o app apenas a moradores da mesma casa, o modelo permite enviar pedidos **1-para-1 (Contatos)** OU **para Grupos (ex: "Casa", "Churrasco")**:

1. **`Usuarios`**
   - `Id` (Guid, PK)
   - `FirebaseUid` (string, Unique, Index)
   - `Nome` (string)
   - `Email` (string, Nullable — Apple permite ocultar e-mail)
   - `CodigoContato` (string, Unique — ex: `CARLOS#849`)
   - `FcmToken` (string, Nullable)
   - `Plano` (Enum: `Free` = 0, `Pro` = 1 — preparado para monetização SaaS futura)
   - `PlanoExpiraEm` (DateTime?, Nullable)
   - `CriadoEm` (DateTime)

2. **`Conexoes`** (Vínculos de contato para evitar spam)
   - `Id` (Guid, PK)
   - `UsuarioOrigemId` (Guid, FK -> Usuarios)
   - `UsuarioDestinoId` (Guid, FK -> Usuarios)
   - `Status` (Enum: `Pendente`, `Aceito`, `Bloqueado`)
   - `CriadoEm` (DateTime)

3. **`Grupos`** (Opcional: Casa, Família, Churrasco)
   - `Id` (Guid, PK)
   - `Nome` (string)
   - `CriadoPorId` (Guid, FK -> Usuarios)
   - `CriadoEm` (DateTime)

4. **`GrupoMembros`**
   - `GrupoId` (Guid, PK/FK -> Grupos)
   - `UsuarioId` (Guid, PK/FK -> Usuarios)
   - `EntrouEm` (DateTime)

5. **`Pedidos`** (O "Traz pra Gente")
   - `Id` (Guid, PK)
   - `Titulo` (string?, Opcional — ex: "Padaria", "Mercado", "Churrasco")
   - `SolicitanteId` (Guid, FK -> Usuarios, Index)
   - `DestinatarioId` (Guid?, FK -> Usuarios, Index, Nullable — preenchido se 1-para-1)
   - `GrupoId` (Guid?, FK -> Grupos, Index, Nullable — preenchido se para Grupo)
   - `Status` (Enum: `Aberto`, `NoMercado`, `Concluido`, `Cancelado`, Index)
   - `CriadoEm` (DateTime)
   - `ConcluidoEm` (DateTime?, Nullable)

6. **`PedidoItens`**
   - `Id` (Guid, PK)
   - `PedidoId` (Guid, FK -> Pedidos, Index)
   - `Descricao` (string — ex: "Pão de sal", "Manteiga 500g")
   - `Quantidade` (string? — ex: "10 un", "1")
   - `Observacao` (string? — ex: "Sem sal")
   - `Comprado` (bool)
   - `EmFalta` (bool — comprador marca quando procurou mas não tinha no mercado)
   - `CompradoPorId` (Guid?, FK -> Usuarios, Nullable)

## 5. Regras Críticas de Segurança SaaS (Multi-Tenant)
- **NUNCA** confiar em `UsuarioId` enviado pelo cliente no body/query. Sempre extrair o `FirebaseUid` do token JWT autenticado no servidor.
- Toda leitura ou escrita em `Pedidos`, `PedidoItens`, `Grupos` e `Conexoes` deve validar no backend se o usuário autenticado é participante (`SolicitanteId`, `DestinatarioId` ou membro de `GrupoId`).

## 6. Fluxo das 5 Telas do MVP (.NET MAUI)
> **Documentação viva detalhada (regras de negócio, endpoints, infraestrutura Azure/Firebase e CI/CD):** consulte sempre `FUNCIONAMENTO_E_INFRA.md`.

1. **LoginPage:** Logo + frase curta + botão nativo (`Continuar com Google` no Android; `Continuar com Apple` e `Google` no iOS). Primeiro login cria usuário e gera `CodigoContato` automaticamente.
2. **HomePage ("Radar do Dia"):** Duas abas: `"Pra eu trazer"` (recebidos + listas pessoais) e `"Meus pedidos"` (enviados). Botão fixo no rodapé `+ Novo Traz pra Gente`. Ícone no topo para Contatos/Grupos.
3. **NovoPedidoPage:** Carrossel horizontal com grupos, contatos aceitos e **`Para mim (Minha lista)`** -> Chips rápidos de título (`Padaria`, `Mercado`, `Farmácia`, `Churrasco`) -> Input contínuo com foco automático (`Enter` adiciona item e limpa campo) + chips de itens recorrentes -> Botão verde `Enviar Pedido`.
4. **MercadoPage (Check-list ao vivo):** Botão de status `Tô indo / No mercado` (notifica solicitante) -> Lista com linhas grandes para uso com uma mão -> Toque risca item e atualiza via SignalR na tela do solicitante -> Botão discreto `Não tinha` (`EmFalta = true`) -> Botões `Finalizar Compra` e `Não posso ir`.
5. **ContatosPage:** Abas `Contatos`, `Grupos` e `Convidar` (cartão com `CodigoContato`, link 48h, WhatsApp e busca por código).
