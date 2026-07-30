using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace _3DGame
{
    public class MyPloxoGame : Game
    {
        private GraphicsDeviceManager _graphics;
        private Model level;
        private Matrix[] boneTransforms = [];
        private Vector3 cameraPos;
        private float yaw;
        private float pitch;
        private float levelRadius = 10f;
        private float movementSpeed = 10f;
        private float farPlane = 2000f;
        private KeyboardState previousKeyboard;
        private bool mouseCaptured = true;

        public MyPloxoGame()
        {
            _graphics = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = 1280,
                PreferredBackBufferHeight = 720,
                IsFullScreen = false,
                HardwareModeSwitch = false,
                SynchronizeWithVerticalRetrace = true
            };
            Window.Title = "3DLight — WASD + mouse | Home: центр | Esc: мышь";
            Window.IsBorderless = false;
            Window.AllowUserResizing = false;
            Content.RootDirectory = "Content";
            IsMouseVisible = false;
            IsFixedTimeStep = false;
        }

        private void CaptureMouse() 
        {
            var center = new Point(Window.ClientBounds.Width / 2, Window.ClientBounds.Height / 2);
            Mouse.SetPosition(center.X, center.Y );
        }

        private void LookAt(Vector3 target)
        {
            var direction = Vector3.Normalize(target - cameraPos);
            yaw = MathF.Atan2(direction.X, direction.Z);
            pitch = MathF.Asin(MathHelper.Clamp(direction.Y, -1f, 1f));
        }

        private void FrameWholeLevel()
        {
            BoundingSphere? levelBounds = null;

            // BoundingSphere каждого mesh задан относительно его parent bone.
            // Переводим сферы в мировые координаты и объединяем в границы уровня.
            foreach (var mesh in level.Meshes)
            {
                var meshBounds = mesh.BoundingSphere.Transform(boneTransforms[mesh.ParentBone.Index]);
                levelBounds = levelBounds.HasValue
                    ? BoundingSphere.CreateMerged(levelBounds.Value, meshBounds)
              : meshBounds;
            }
            var bounds = levelBounds ?? new BoundingSphere(Vector3.Zero, 10f);
            levelRadius = MathF.Max(bounds.Radius, 1f);
            movementSpeed = MathF.Max(levelRadius * 0.35f, 10f);
            farPlane = MathF.Max(levelRadius * 8f, 2000f);
            // Камера находится перед центром геометрии, а не внутри платформы.
            // При этом её взгляд направлен точно в вычисленный центр FBX-уровня.
            cameraPos = bounds.Center + new Vector3(0f, levelRadius * 0.25f, levelRadius * 1.35f);
            LookAt(bounds.Center);
        }

        private Vector3 Forward() => Vector3.Normalize(new Vector3(
        MathF.Sin(yaw) * MathF.Cos(pitch),
        MathF.Sin(pitch),
        MathF.Cos(yaw) * MathF.Cos(pitch)));

        protected override void Initialize()
        {
            // TODO: Add your initialization logic here
            var display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            Window.Position = new Point(
        Math.Max(0, (display.Width - Window.ClientBounds.Width) / 2),
        Math.Max(0, (display.Height - Window.ClientBounds.Height) / 2));

            base.Initialize();
            CaptureMouse();
        }

        protected override void LoadContent()
        {
            // Content Pipeline уже разобрал FBX: здесь получаем готовые меши,
            // материалы, UV и Texture2D, если текстура назначена внутри FBX.
            level = Content.Load<Model>("kit");
            boneTransforms = new Matrix[level.Bones.Count];
            level.CopyAbsoluteBoneTransformsTo(boneTransforms);

            // FBX может быть экспортирован в метрах, сантиметрах или с объектами
            // далеко от Blender Origin. Поэтому старт и скорость берём не из
            // фиксированных чисел, а из реального размера загруженной модели.
            FrameWholeLevel();
            Window.Title = $"3DLight — FBX: {level.Meshes.Count} meshes | Home: центр | Esc: мышь";

            // TODO: use this.Content to load your game content here
        }

        protected override void Update(GameTime gameTime)
        {
            var keyboard = Keyboard.GetState();

            // Home в любой момент возвращает камеру к общему виду всего уровня.
            if (keyboard.IsKeyDown(Keys.Home) && previousKeyboard.IsKeyUp(Keys.Home))
                FrameWholeLevel();

            if (keyboard.IsKeyDown(Keys.Escape) && previousKeyboard.IsKeyUp(Keys.Escape))
            {
                mouseCaptured = !mouseCaptured;
                IsMouseVisible = !mouseCaptured;
                if (mouseCaptured) CaptureMouse();
            }

            if (mouseCaptured && IsActive)
            {
                // Мышь каждый кадр возвращается в центр окна. Разница между её
                // текущей позицией и центром превращается в поворот камеры.
                var center = new Point(Window.ClientBounds.Width / 2, Window.ClientBounds.Height / 2);
                var mouse = Mouse.GetState();
                yaw -= (mouse.X - center.X) * 0.004f;
                pitch -= (mouse.Y - center.Y) * 0.004f;
                pitch = MathHelper.Clamp(pitch, -1.54f, 1.54f);
                Mouse.SetPosition(center.X, center.Y);
            }

            var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            var forward = Forward();

            // Для WASD берём направление камеры без вертикального наклона:
            // взгляд вверх не должен заставлять W поднимать камеру в воздух.
            var flatForward = Vector3.Normalize(new Vector3(forward.X, 0, forward.Z));
            var right = Vector3.Normalize(Vector3.Cross(flatForward, Vector3.Up));
            var movement = Vector3.Zero;
            if (keyboard.IsKeyDown(Keys.W)) movement += flatForward;
            if (keyboard.IsKeyDown(Keys.S)) movement -= flatForward;
            if (keyboard.IsKeyDown(Keys.D)) movement += right;
            if (keyboard.IsKeyDown(Keys.A)) movement -= right;
            if (keyboard.IsKeyDown(Keys.Space)) movement += Vector3.Up;
            if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.C)) movement -= Vector3.Up;
            if (movement != Vector3.Zero)
            {
                movement.Normalize();
                // Обычная скорость пересекает примерно треть уровня за секунду,
                // Shift ускоряет её в четыре раза.
                var speed = keyboard.IsKeyDown(Keys.LeftShift) ? movementSpeed * 4f : movementSpeed;
                cameraPos += movement * speed * dt;
            }

            previousKeyboard = keyboard;
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(new Color(20, 27, 39));
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            // CullNone показывает обе стороны полигонов. Для черновых уровней это
            // удобнее: платформа не исчезнет из-за перевёрнутого face в Blender.
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;

            var view = Matrix.CreateLookAt(cameraPos, cameraPos + Forward(), Vector3.Up);
            var projection = Matrix.CreatePerspectiveFieldOfView(
                MathHelper.ToRadians(70),
                GraphicsDevice.Viewport.AspectRatio,
                0.05f,
                farPlane);

            // В FBX каждый mesh может иметь свой материал и свою текстуру.
            // ModelProcessor создаёт для них BasicEffect автоматически.
            foreach (var mesh in level.Meshes)
            {
                foreach (BasicEffect meshEffect in mesh.Effects)
                {
                    // Материал (включая Texture и DiffuseColor) уже находится в
                    // meshEffect. Здесь добавляем только положение модели и камеры.
                    meshEffect.World = boneTransforms[mesh.ParentBone.Index];
                    meshEffect.View = view;
                    meshEffect.Projection = projection;
                    meshEffect.LightingEnabled = true;
                    meshEffect.PreferPerPixelLighting = true;
                    meshEffect.AmbientLightColor = new Vector3(0.35f);
                    meshEffect.DirectionalLight0.Enabled = true;
                    meshEffect.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.7f, -1f, -0.4f));
                    meshEffect.DirectionalLight0.DiffuseColor = Vector3.One;
                }
                mesh.Draw();
            }

            base.Draw(gameTime);
        }
    }
}
