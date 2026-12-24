<script lang="ts">
  import { icons, type IconName } from './icons';

  let { name, size = 24 }: { name: IconName; size?: number } = $props();
</script>

<svg class="icon" aria-hidden="true" width={size} height={size} viewBox="0 0 256 256"><path fill="currentColor" d={icons[name]} /></svg>
