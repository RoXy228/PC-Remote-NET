const localPanel = document.getElementById("local-panel");
const internetPanel = document.getElementById("internet-panel");
const modeButtons = document.querySelectorAll(".mode-btn");

function setActiveMode(mode) {
  if (mode === "local") {
    localPanel.classList.add("active-panel");
    internetPanel.classList.remove("active-panel");
  } else {
    internetPanel.classList.add("active-panel");
    localPanel.classList.remove("active-panel");
  }

  modeButtons.forEach((button) => {
    button.classList.toggle("active", button.dataset.mode === mode);
  });
}

modeButtons.forEach((button) => {
  button.addEventListener("click", () => setActiveMode(button.dataset.mode));
});

const modal = document.getElementById("ddnsModal");
const triggers = document.querySelectorAll(".ddns-link");
const closeButton = document.querySelector(".modal .close");

triggers.forEach((trigger) => {
  trigger.addEventListener("click", (event) => {
    event.preventDefault();
    modal.style.display = "block";
  });
});

if (closeButton) {
  closeButton.addEventListener("click", () => {
    modal.style.display = "none";
  });
}

window.addEventListener("click", (event) => {
  if (event.target === modal) {
    modal.style.display = "none";
  }
});
