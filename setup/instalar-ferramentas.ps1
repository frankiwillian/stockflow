# =====================================================================
#  StockFlow - instalacao das ferramentas no Windows 10/11
#
#  Como rodar (PowerShell, dentro da pasta do projeto):
#    powershell -ExecutionPolicy Bypass -File .\setup\instalar-ferramentas.ps1
#
#  Alguns instaladores (Docker, .NET) vao pedir confirmacao de administrador.
#  Pode rodar de novo quantas vezes quiser: o que ja estiver instalado e pulado.
# =====================================================================

$ErrorActionPreference = 'Continue'

function Titulo($texto) { Write-Host "`n==> $texto" -ForegroundColor Cyan }
function Aviso($texto)  { Write-Host "    $texto" -ForegroundColor Yellow }
function Ok($texto)     { Write-Host "    $texto" -ForegroundColor Green }

function Atualizar-Path {
    $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' +
                [Environment]::GetEnvironmentVariable('Path', 'User') + ';' +
                "$env:USERPROFILE\.dotnet\tools;$env:USERPROFILE\.local\bin"
}

function Instalar-Winget($id, $nome) {
    Titulo "$nome ($id)"
    winget list --id $id -e --accept-source-agreements *> $null
    if ($LASTEXITCODE -eq 0) { Ok "ja instalado, pulando."; return }
    winget install --id $id -e --accept-source-agreements --accept-package-agreements
}

# ---------------------------------------------------------------------
# 0. winget
# ---------------------------------------------------------------------
if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
    Write-Host "winget nao encontrado. Instale o 'Instalador de Aplicativo' (App Installer) pela Microsoft Store e rode de novo." -ForegroundColor Red
    exit 1
}

# ---------------------------------------------------------------------
# 1. Programas
# ---------------------------------------------------------------------
$pacotes = @(
    @('Git.Git',                     'Git for Windows (o Claude Code usa o bash dele)'),
    @('GitHub.cli',                  'GitHub CLI - gh (issues, PRs, Projects)'),
    @('Microsoft.DotNet.SDK.10',     '.NET 10 SDK (LTS)'),
    @('OpenJS.NodeJS.LTS',           'Node.js LTS (Angular)'),
    @('Docker.DockerDesktop',        'Docker Desktop (SQL Server, RabbitMQ, Redis)'),
    @('Microsoft.VisualStudioCode',  'VS Code'),
    @('Microsoft.AzureCLI',          'Azure CLI (deploy no Sprint 6)')
)
foreach ($p in $pacotes) { Instalar-Winget $p[0] $p[1] }
Atualizar-Path

# ---------------------------------------------------------------------
# 2. Claude Code (instalador nativo oficial - atualiza sozinho)
# ---------------------------------------------------------------------
Titulo "Claude Code"
if (Get-Command claude -ErrorAction SilentlyContinue) {
    Ok "ja instalado: $(claude --version)"
} else {
    Invoke-RestMethod https://claude.ai/install.ps1 | Invoke-Expression
    Atualizar-Path
}

# ---------------------------------------------------------------------
# 3. Ferramentas globais (.NET e Node)
# ---------------------------------------------------------------------
Titulo "Ferramentas .NET (csharp-ls para o plugin csharp-lsp, dotnet-ef)"
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    # csharp-ls fixado em 0.28.0: o pacote 0.29.0 no NuGet veio sem DotnetToolSettings.xml e nao instala.
    $ferramentas = [ordered]@{ 'csharp-ls' = '0.28.0'; 'dotnet-ef' = $null }
    foreach ($tool in $ferramentas.Keys) {
        $versao = $ferramentas[$tool]
        $extra = if ($versao) { @('--version', $versao) } else { @() }
        $ErrorActionPreference = 'SilentlyContinue'
        dotnet tool install --global $tool @extra 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) { dotnet tool update --global $tool @extra 2>&1 | Out-Null }
        $ok = ($LASTEXITCODE -eq 0)
        $ErrorActionPreference = 'Continue'
        if ($ok) { Ok "$tool ok" } else { Aviso "$tool falhou. Rode 'dotnet tool install --global $tool' para ver o erro." }
    }
} else {
    Aviso "dotnet ainda nao esta no PATH. Feche este terminal, abra outro e rode o script de novo."
}

Titulo "Ferramentas Node (typescript-language-server para o plugin typescript-lsp, Angular CLI)"
if (Get-Command npm -ErrorAction SilentlyContinue) {
    npm install -g typescript typescript-language-server @angular/cli
} else {
    Aviso "npm ainda nao esta no PATH. Feche este terminal, abra outro e rode o script de novo."
}

# ---------------------------------------------------------------------
# 4. Git: identidade e padroes
# ---------------------------------------------------------------------
Titulo "Configuracao do Git"
if (-not (git config --global user.name))  { git config --global user.name  (Read-Host "    Seu nome para os commits") }
if (-not (git config --global user.email)) { git config --global user.email (Read-Host "    Seu e-mail do GitHub") }
git config --global init.defaultBranch main
git config --global core.autocrlf true
git config --global pull.rebase false
Ok "user.name = $(git config --global user.name) | user.email = $(git config --global user.email)"

# ---------------------------------------------------------------------
# 5. GitHub CLI: login com os escopos que o projeto precisa
#    workflow -> permite enviar arquivos de .github/workflows (CI)
#    project  -> permite criar e mover cards no GitHub Projects (quadro Scrum)
# ---------------------------------------------------------------------
Titulo "Login no GitHub (gh)"
gh auth status *> $null
if ($LASTEXITCODE -ne 0) {
    gh auth login --hostname github.com --git-protocol https --web --scopes "workflow,project"
} else {
    $status = gh auth status 2>&1 | Out-String
    if ($status -notmatch 'workflow' -or $status -notmatch 'project') {
        Aviso "ja logado, mas faltam os escopos workflow/project. Abrindo o navegador para autorizar..."
        gh auth refresh --hostname github.com --scopes "workflow,project"
    } else {
        Ok "ja logado com os escopos necessarios."
    }
}
gh auth setup-git

# ---------------------------------------------------------------------
# 6. Conferencia final
# ---------------------------------------------------------------------
Titulo "Versoes instaladas"
Atualizar-Path
$checks = [ordered]@{
    'git'      = { git --version }
    'gh'       = { (gh --version | Select-Object -First 1) }
    'dotnet'   = { (dotnet --list-sdks) -join ' | ' }
    'node'     = { node --version }
    'ng'       = { (ng version --skip-git 2>$null | Select-String 'Angular CLI') }
    'docker'   = { docker --version }
    'az'       = { (az version --output tsv 2>$null | Select-Object -First 1) }
    'claude'   = { claude --version }
    'csharp-ls'= { if (Get-Command csharp-ls -ErrorAction SilentlyContinue) { 'ok' } else { throw } }
    'typescript-language-server' = { if (Get-Command typescript-language-server -ErrorAction SilentlyContinue) { 'ok' } else { throw } }
}
foreach ($nome in $checks.Keys) {
    try { $v = & $checks[$nome]; Ok ("{0,-28} {1}" -f $nome, $v) }
    catch { Aviso ("{0,-28} NAO ENCONTRADO - abra um terminal novo e rode o script de novo" -f $nome) }
}

Write-Host ""
Write-Host "Proximos passos:" -ForegroundColor Cyan
Write-Host "  1. Abra o Docker Desktop uma vez e aceite os termos (ele pode pedir para ativar o WSL 2 e reiniciar o PC)."
Write-Host "  2. Abra um terminal NOVO nesta pasta e rode:  claude"
Write-Host "  3. Siga o arquivo COMECE-AQUI.md (login, plugins e prompt inicial)."
