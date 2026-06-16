# 🎮 ESTAGIÁRIO DA FARIA LIMA 4: MEU CHEFE TENTOU DAR COACHING PRO CAPETA E ABRIU UM PORTAL PARA O INFERNO NO MEIO DO ESCRITORIO E PRECISO FECHAR

Este guia explica como clonar e rodar o projeto corretamente no seu computador (Windows).

> 📖 Para a **documentação dos sistemas de gameplay** (geração de salas, jumpscare, portas,
> scripts e parâmetros), veja [DOCUMENTACAO.md](DOCUMENTACAO.md).

---

## 📋 Pré-requisitos

Antes de começar, instale:

- Git
- Git LFS
- Unity Hub

---

## 🚀 Passo a passo

### 1. Instalar o Git LFS

Após instalar o Git LFS, abra o **Git Bash** e rode:

```bash
git lfs install
```

---

### 2. Clonar o repositório

```bash
git clone https://github.com/seu-user/seu-repo.git
cd seu-repo
```

---

### 3. Baixar arquivos grandes (IMPORTANTE)

```bash
git lfs pull
```

> Sem esse passo, texturas, modelos e áudios podem não funcionar corretamente.

---

### 4. Instalar a versão correta da Unity

1. Abra o arquivo:

```
ProjectSettings/ProjectVersion.txt
```

2. Veja a versão da Unity utilizada no projeto
3. Instale essa versão no Unity Hub

---

### 5. Abrir o projeto

1. Abra o **Unity Hub**
2. Clique em **Add**
3. Selecione a pasta do projeto
4. Clique em **Open**

---

## ⏳ Primeira execução

Na primeira vez que abrir:

- O Unity vai recriar a pasta `Library/`
- Vai importar todos os assets

Isso pode levar alguns minutos — é normal.

---

## ⚠️ Problemas comuns

### ❌ Assets faltando ou quebrados

```bash
git lfs pull
```

---

### ❌ Projeto não abre

- Verifique se a versão da Unity está correta

---

### ❌ Cena rosa (problema de shader)

No Unity:

```
Assets → Reimport All
```

---

## 📦 Estrutura do projeto

Arquivos importantes versionados:

```
Assets/
ProjectSettings/
Packages/
```

Arquivos ignorados (não versionados):

```
Library/
Temp/
Build/
Logs/
```

---

## 📌 Resumo rápido

```bash
git lfs install
git clone <repo>
cd <repo>
git lfs pull
```

Depois:

- Abrir no Unity Hub

---

## 🤝 Contribuição

- Sempre rode `git lfs pull` antes de começar
- Evite mexer na mesma cena que outra pessoa
- Faça commits frequentes

---

## 🚀 Pronto!

Agora você já pode rodar e desenvolver o projeto normalmente.
