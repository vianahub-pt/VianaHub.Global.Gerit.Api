using Xunit;

// O catálogo SQL de certificação é compartilhado entre as fixtures; as corridas
// de concorrência da aplicação continuam explícitas dentro de cada teste.
[assembly: CollectionBehavior(DisableTestParallelization = true, MaxParallelThreads = 1)]
