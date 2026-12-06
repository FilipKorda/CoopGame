var g = UnityEngine.GameObject.Find("Mechanics/Code Hint/Hint Button/Cap");
return "cap=" + (g != null) + " graspable=" + (g && g.GetComponent<CoopGame.Graspable>()) + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
