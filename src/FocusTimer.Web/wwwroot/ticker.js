// Marca el ritmo de la app. Los temporizadores de un worker no se frenan tanto como los de una pestaña
// en segundo plano, así los avisos llegan a su hora aunque la pestaña no esté a la vista.
let id = 0;
onmessage = e => {
  clearInterval(id);
  id = setInterval(() => postMessage(0), e.data);
};
